using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using Microsoft.JSInterop;

namespace Bit.Bmage;

/// <summary>
/// The JavaScript boundary in Bmage. Everything the browser does for it (format codecs, the editor's working proxy,
/// capability probing, clipboard, camera, downloads, text measurement) goes through this module; the image processing
/// engine itself stays in C#.
/// </summary>
/// <remarks>
/// Pixel and file bytes cross the boundary as raw streams rather than base64 JSON, so a 24 megapixel image costs one
/// buffer copy instead of a 33% inflated string. Metadata travels separately as a tiny JSON payload. On WebAssembly the
/// pixel-heavy calls go through <see cref="BmageBrowserPixels"/> instead, which hands the module views of .NET memory.
/// </remarks>
public sealed class BmageBrowserImageInterop : IAsyncDisposable
{
    private const string ModulePath = "./_content/Bit.Bmage.Blazor/bit-bmage.js";

    /// <summary>Members the JSON serialiser needs on interop result types, so trimming keeps them.</summary>
    private const DynamicallyAccessedMemberTypes JsonMembers =
        DynamicallyAccessedMemberTypes.PublicConstructors |
        DynamicallyAccessedMemberTypes.PublicFields |
        DynamicallyAccessedMemberTypes.PublicProperties;

    private readonly IJSRuntime _jsRuntime;
    private readonly BmageOptions? _options;
    private readonly SemaphoreSlim _moduleLock = new(1, 1);
    private SynchronizationContext? _context;
    private IJSObjectReference? _module;
    private bool _disposed;

    public BmageBrowserImageInterop(IJSRuntime jsRuntime) : this(jsRuntime, null) { }

    /// <param name="jsRuntime">The runtime the module is loaded through.</param>
    /// <param name="options">Settings the module is configured with once loaded, such as <see cref="BmageOptions.MaxCodecWorkers"/>.</param>
    public BmageBrowserImageInterop(IJSRuntime jsRuntime, BmageOptions? options)
    {
        _jsRuntime = jsRuntime ?? throw new ArgumentNullException(nameof(jsRuntime));
        _options = options;
        _context = SynchronizationContext.Current;
    }

    /// <summary>
    /// Maximum number of bytes accepted from a single JavaScript stream. Guards against a hostile or buggy page
    /// streaming unbounded data into the .NET heap. Defaults to 512 MB.
    /// </summary>
    public long MaxStreamBytes { get; set; } = 512L * 1024 * 1024;

    /// <summary>
    /// How long the browser may take to answer the calls every other one waits for, loading the module and probing its
    /// capabilities. Over a circuit an answer can be lost with the connection, and a call that waited for it forever would
    /// hold up every later one. A call given a token, as Bmage's are, is exempt from Blazor's own timeout, whose default
    /// this is. In WebAssembly no answer gets lost, and a busy page may be slow to give it, so there is no limit.
    /// </summary>
    internal TimeSpan AnswerTimeout { get; set; } = OperatingSystem.IsBrowser() ? Timeout.InfiniteTimeSpan : TimeSpan.FromMinutes(1);

    /// <summary>True once the JS module has been loaded.</summary>
    public bool IsLoaded => _module is not null;

    /// <summary>
    /// Loads the JS module if needed. Callers should invoke this from <c>OnAfterRenderAsync</c> rather than during
    /// prerendering, where no browser exists.
    /// </summary>
    public async ValueTask<IJSObjectReference> GetModuleAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _context ??= SynchronizationContext.Current;
        if (_module is { } loaded) return loaded;
        await _moduleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_module is { } existing) return existing;
            using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limited.CancelAfter(AnswerTimeout);
            try
            {
                var module = await _jsRuntime.InvokeAsync<IJSObjectReference>("import", limited.Token, ModulePath).ConfigureAwait(false);
                if (_disposed)
                {
                    // Disposal ran while the import was in flight. Release what we just imported rather than
                    // storing it, or the reference would outlive the object that owns it.
                    await DisposeModuleQuietlyAsync(module).ConfigureAwait(false);
                    throw new ObjectDisposedException(nameof(BmageBrowserImageInterop));
                }
                // Configured before anyone else can use it, so no codec work starts under the defaults first.
                if (_options?.MaxCodecWorkers is { } workers)
                {
                    try
                    {
                        await module.InvokeVoidAsync("configureWorkers", limited.Token, workers).ConfigureAwait(false);
                    }
                    catch (JSException)
                    {
                        // A module older than this package, still served from a browser or service worker cache, has no
                        // configureWorkers. Its codecs work all the same, under their own defaults.
                    }
                    catch
                    {
                        // Cancelled, or the circuit went away: nothing holds the module, so release it before giving up.
                        await DisposeModuleQuietlyAsync(module).ConfigureAwait(false);
                        throw;
                    }
                }
                _module = module;
                return module;
            }
            catch (OperationCanceledException ex) when (limited.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new BmageImageCapabilityException(
                    $"The browser did not answer within {AnswerTimeout.TotalSeconds:0.#} seconds while loading the Bmage browser module from '{ModulePath}'. " +
                    "The connection to it may have dropped; the next call tries again.", ex);
            }
            catch (JSException ex)
            {
                throw new BmageImageCapabilityException(
                    $"Could not load the Bmage browser module from '{ModulePath}'. " +
                    "Check that the Bit.Bmage.Blazor package's static web assets are served, and that this code runs after the component is interactive rather than during prerendering. " +
                    $"The browser reported: {ex.Message}");
            }
            catch (InvalidOperationException ex)
            {
                throw new BmageImageCapabilityException(
                    "JavaScript interop is not available yet. Browser-backed image operations only work once the component is interactive; " +
                    "call them from OnAfterRenderAsync or an event handler, not during prerendering or OnInitializedAsync on the server. " +
                    $"The runtime reported: {ex.Message}", ex);
            }
        }
        finally
        {
            _moduleLock.Release();
        }
    }

    /// <summary>Invokes a module function that returns no value.</summary>
    public async ValueTask InvokeVoidAsync(string identifier, CancellationToken cancellationToken = default, params object?[] args)
    {
        var module = await GetModuleAsync(cancellationToken).ConfigureAwait(false);
        await module.InvokeVoidAsync(identifier, cancellationToken, args).ConfigureAwait(false);
    }

    /// <summary>Invokes a module function that returns a JSON-serialisable value.</summary>
    public async ValueTask<TResult> InvokeAsync<[DynamicallyAccessedMembers(JsonMembers)] TResult>(string identifier, CancellationToken cancellationToken = default, params object?[] args)
    {
        var module = await GetModuleAsync(cancellationToken).ConfigureAwait(false);
        return await module.InvokeAsync<TResult>(identifier, cancellationToken, args).ConfigureAwait(false);
    }

    /// <summary>
    /// Invokes a module function that returns a byte result handle, reads its metadata and payload, then releases the
    /// browser-side buffer.
    /// </summary>
    public ValueTask<BmageBrowserBytes<TInfo>> InvokeForBytesAsync<[DynamicallyAccessedMembers(JsonMembers)] TInfo>(string identifier, CancellationToken cancellationToken = default, params object?[] args)
        where TInfo : class
        => InvokeForCheckedBytesAsync<TInfo>(identifier, null, cancellationToken, args);

    /// <summary>
    /// As <see cref="InvokeForBytesAsync{TInfo}"/>, with a check that sees the result's metadata and the payload's length before
    /// any of the payload is read. A check that throws keeps the payload out of .NET memory, which over a circuit is the
    /// server's.
    /// </summary>
    internal async ValueTask<BmageBrowserBytes<TInfo>> InvokeForCheckedBytesAsync<[DynamicallyAccessedMembers(JsonMembers)] TInfo>(string identifier, Action<TInfo?, long>? check, CancellationToken cancellationToken, params object?[] args)
        where TInfo : class
    {
        var module = await GetModuleAsync(cancellationToken).ConfigureAwait(false);
        IJSObjectReference? handle = null;
        try
        {
            handle = await module.InvokeAsync<IJSObjectReference?>(identifier, cancellationToken, args).ConfigureAwait(false);
            if (handle is null) return BmageBrowserBytes<TInfo>.Empty;
            var info = await handle.InvokeAsync<TInfo>("info", cancellationToken).ConfigureAwait(false);
            var bytes = await ReadBytesOnContextAsync(handle, check is null ? null : length => check(info, length), cancellationToken).ConfigureAwait(false);
            return new BmageBrowserBytes<TInfo>(info, bytes);
        }
        finally
        {
            if (handle is not null)
            {
                try
                {
                    await handle.InvokeVoidAsync("dispose", CancellationToken.None).ConfigureAwait(false);
                }
                catch (JSException) { /* the page may already be gone */ }
                catch (JSDisconnectedException) { /* circuit closed */ }
                catch (ObjectDisposedException) { /* runtime shutting down */ }
                await handle.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Runs <see cref="ReadBytesAsync"/> on the renderer's context, wherever the call came from. Blazor Server numbers and
    /// keeps the open streams of a circuit in state only the renderer's thread may touch: opened from another one while the
    /// page uploads something else, two streams can get each other's bytes.
    /// </summary>
    private Task<BmagePooledBytes> ReadBytesOnContextAsync(IJSObjectReference handle, Action<long>? check, CancellationToken cancellationToken)
    {
        if (_context is not { } context || ReferenceEquals(context, SynchronizationContext.Current))
            return ReadBytesAsync(handle, check, cancellationToken).AsTask();

        var completion = new TaskCompletionSource<BmagePooledBytes>(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Post(async _ =>
        {
            try
            {
                completion.SetResult(await ReadBytesAsync(handle, check, cancellationToken).ConfigureAwait(false));
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        }, null);
        return completion.Task;
    }

    /// <summary>
    /// Reads a byte handle's payload directly into a pooled buffer, avoiding the intermediate array a plain
    /// <c>byte[]</c> return would allocate. Stays on the context it is called on, which has to be the renderer's.
    /// </summary>
    private async ValueTask<BmagePooledBytes> ReadBytesAsync(IJSObjectReference handle, Action<long>? check, CancellationToken cancellationToken)
    {
        // Only a reference to the payload: none of it is transferred until the stream is opened.
        await using var reference = await handle.InvokeAsync<IJSStreamReference>("bytes", cancellationToken).ConfigureAwait(true);
        check?.Invoke(reference.Length);
        if (reference.Length > MaxStreamBytes)
            throw new BmageImageLimitExceededException($"The browser returned {reference.Length} bytes, which exceeds the {MaxStreamBytes} byte interop limit. Raise BmageBrowserImageInterop.MaxStreamBytes if this is expected.");
        // A single .NET buffer cannot exceed int.MaxValue, so refuse here rather than truncating the cast and
        // renting a nonsensical length. This only triggers when MaxStreamBytes has been raised above 2 GB.
        if (reference.Length > int.MaxValue)
            throw new BmageImageLimitExceededException($"The browser returned {reference.Length} bytes, which is larger than a single buffer can hold.");
        var length = (int)reference.Length;
        await using var stream = await reference.OpenReadStreamAsync(MaxStreamBytes, cancellationToken).ConfigureAwait(true);
        var owner = MemoryPool<byte>.Shared.Rent(length);
        try
        {
            var memory = owner.Memory[..length];
            var read = 0;
            while (read < length)
            {
                var n = await stream.ReadAsync(memory[read..], cancellationToken).ConfigureAwait(true);
                if (n == 0) break;
                read += n;
            }
            if (read < length)
            {
                owner.Dispose();
                throw new BmageImageDecodeException($"The browser stream ended after {read} of {length} bytes.");
            }
            return new BmagePooledBytes(owner, length);
        }
        catch
        {
            owner.Dispose();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        var module = _module;
        _module = null;
        if (module is not null)
        {
            try
            {
                await module.InvokeVoidAsync("releaseResources").ConfigureAwait(false);
                await module.DisposeAsync().ConfigureAwait(false);
            }
            catch (JSDisconnectedException) { /* circuit already closed */ }
            catch (JSException) { /* page navigating away */ }
            catch (ObjectDisposedException) { /* runtime shutting down */ }
        }
        _moduleLock.Dispose();
    }

    private static async ValueTask DisposeModuleQuietlyAsync(IJSObjectReference module)
    {
        try
        {
            await module.DisposeAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException) { /* the browser did not answer */ }
        catch (JSDisconnectedException) { /* circuit already closed */ }
        catch (JSException) { /* page navigating away */ }
        catch (ObjectDisposedException) { /* runtime shutting down */ }
    }
}
