using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace Bit.Bmage;

/// <summary>
/// Loads images from any browser source into an <see cref="BmageImageBuffer"/>: file inputs, drag and drop, the clipboard,
/// the camera, remote URLs and raw bytes.
/// </summary>
public sealed class BmageImageLoader
{
    private readonly BmageImageProcessorFactory _processors;
    private readonly BmageBrowserImageInterop _interop;
    private readonly IBmageImageCapabilityProvider _capabilities;

    public BmageImageLoader(BmageImageProcessorFactory processors, BmageBrowserImageInterop interop, IBmageImageCapabilityProvider capabilities)
    {
        _processors = processors ?? throw new ArgumentNullException(nameof(processors));
        _interop = interop ?? throw new ArgumentNullException(nameof(interop));
        _capabilities = capabilities ?? throw new ArgumentNullException(nameof(capabilities));
    }

    /// <summary>Maximum encoded size accepted for a single image. Defaults to 64 MB.</summary>
    public long MaxSourceBytes { get; set; } = 64L * 1024 * 1024;

    /// <summary>Loads an image from any source. The caller owns the returned buffer.</summary>
    public ValueTask<BmageImageBuffer> LoadAsync(BmageImageSource source, BmageDecodeOptions? options = null, CancellationToken cancellationToken = default)
        => LoadAsync(source, options, leaveContext: false, cancellationToken);

    // leaveContext has an image already in memory decoded away from the caller's thread, as one that had to be read is.
    private async ValueTask<BmageImageBuffer> LoadAsync(BmageImageSource source, BmageDecodeOptions? options, bool leaveContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Read before anything is asked of the browser. Over a circuit an open browser file is already being sent, and
        // once its buffer is full no answer from the browser gets past it until it is read.
        using var buffer = source.IsRemote ? null : await source.ReadAsync(MaxSourceBytes, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (leaveContext) await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        var processor = await _processors.GetAsync(cancellationToken).ConfigureAwait(false);
        options ??= new BmageDecodeOptions { Limits = processor.Limits };
        if (options.FileName is null && source.FileName is not null) options = options with { FileName = source.FileName };

        if (buffer is null)
        {
            var (url, withCredentials) = source.GetRemoteRequest();
            return await LoadFromUrlAsync(processor, url, withCredentials, options, cancellationToken).ConfigureAwait(false);
        }

        if (buffer.Length == 0) throw new BmageImageDecodeException($"'{source.FileName ?? "The file"}' is empty.");
        return await processor.DecodeAsync(buffer.Memory, options, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Loads an image from a file input or drop zone.</summary>
    public ValueTask<BmageImageBuffer> LoadAsync(IBrowserFile file, BmageDecodeOptions? options = null, CancellationToken cancellationToken = default)
        => LoadAsync(BmageImageSource.FromBrowserFile(file), options, cancellationToken);

    /// <summary>Loads an image from raw encoded bytes.</summary>
    public ValueTask<BmageImageBuffer> LoadAsync(ReadOnlyMemory<byte> bytes, BmageDecodeOptions? options = null, CancellationToken cancellationToken = default)
        => LoadAsync(BmageImageSource.FromBytes(bytes), options, cancellationToken);

    /// <summary>
    /// Loads several images, reporting progress and collecting per-file failures instead of aborting on the first bad file.
    /// Cancelling disposes the images loaded so far.
    /// </summary>
    /// <param name="sources">
    /// The images, loaded one after another. A sequence that makes its sources as it is walked, such as a <c>Select</c>
    /// over picked files, is walked as the images load, so a stream it opens is read before the next one is opened.
    /// </param>
    /// <param name="options">How the images are decoded.</param>
    /// <param name="progress">
    /// Told after each image how many are done, and how many there are. A sequence that cannot tell its length without
    /// being walked reports the number done as the total.
    /// </param>
    /// <param name="cancellationToken">Stops the loading.</param>
    public async ValueTask<IReadOnlyList<BmageImageLoadResult>> LoadManyAsync(
        IEnumerable<BmageImageSource> sources,
        BmageDecodeOptions? options = null,
        IProgress<(int Completed, int Total)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sources);
        // A collection holds its sources already, so it is copied, and may change while they load. Anything else may make
        // them as it is walked: walking it up front would open every picked file at once, and over a circuit the ones
        // waiting their turn hold back the one being read.
        if (sources is ICollection<BmageImageSource>) sources = sources.ToArray();
        sources.TryGetNonEnumeratedCount(out var total);
        var results = new List<BmageImageLoadResult>(total);
        try
        {
            // Cancellation is left to LoadAsync, which closes a stream it does not read.
            foreach (var source in sources)
            {
                try
                {
                    // Back to the caller's context, where the next file is opened: Blazor Server numbers and keeps the
                    // open streams of a circuit in state only the renderer's thread may touch.
                    var image = await LoadAsync(source, options, leaveContext: true, cancellationToken).ConfigureAwait(true);
                    results.Add(BmageImageLoadResult.Success(source, image));
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // A source that gave up by itself, such as a download that timed out, included.
                    results.Add(BmageImageLoadResult.Failure(source, ex));
                }
                progress?.Report((results.Count, Math.Max(total, results.Count)));
            }
            return results;
        }
        catch
        {
            foreach (var result in results) result.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Loads the image currently on the clipboard, or null when there is none. Requires a user gesture and clipboard
    /// permission in most browsers.
    /// </summary>
    public async ValueTask<BmageImageBuffer?> LoadFromClipboardAsync(BmageDecodeOptions? options = null, CancellationToken cancellationToken = default)
    {
        var capabilities = await _capabilities.GetAsync(cancellationToken).ConfigureAwait(false);
        if (!capabilities.SupportsClipboardRead)
            throw new BmageImageCapabilityException("This browser cannot read images from the clipboard. Offer a file picker or a paste target instead.");
        var processor = await _processors.GetAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using var result = await _interop.InvokeForBytesAsync<ClipboardInfo>("readClipboardImage", cancellationToken, MaxSourceBytes).ConfigureAwait(false);
            // An image past the limit is refused by its size, before the browser reads it.
            if (result.Info is { TooLarge: true } refused)
                throw new BmageImageLimitExceededException($"The image on the clipboard is {refused.Size:N0} bytes, larger than the {MaxSourceBytes:N0} bytes allowed.");
            if (!result.HasValue || result.Bytes.Length == 0) return null;
            return await processor.DecodeAsync(result.Bytes.Memory, options ?? new BmageDecodeOptions { Limits = processor.Limits }, cancellationToken).ConfigureAwait(false);
        }
        catch (JSException ex)
        {
            throw new BmageImageCapabilityException($"Reading the clipboard failed. The browser may have denied permission: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Calls <paramref name="onImage"/> with every image the user pastes into the page (Ctrl+V or Cmd+V). Unlike
    /// <see cref="LoadFromClipboardAsync"/> this needs no clipboard permission, because the browser hands a paste event
    /// its data directly. Pastes without an image, such as text into a field, are left alone. Dispose the result to
    /// stop listening.
    /// </summary>
    /// <param name="onImage">Receives the decoded image, which the callee owns.</param>
    /// <param name="onError">Receives decode failures and oversized pastes. When null they are not reported.</param>
    /// <param name="options">How pasted images are decoded.</param>
    public async ValueTask<IAsyncDisposable> ListenForPasteAsync(Func<BmageImageBuffer, Task> onImage, Func<Exception, Task>? onError = null, BmageDecodeOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(onImage);
        var subscription = new PasteSubscription(this, onImage, onError, options);
        try
        {
            subscription.Id = await _interop.InvokeAsync<int>("listenForPaste", CancellationToken.None, subscription.Reference, MaxSourceBytes).ConfigureAwait(false);
        }
        catch
        {
            await subscription.DisposeAsync().ConfigureAwait(false);
            throw;
        }
        return subscription;
    }

    /// <summary>The target of the page's paste listener; JavaScript calls back into it with each pasted image.</summary>
    internal sealed class PasteSubscription : IAsyncDisposable
    {
        private readonly BmageImageLoader _loader;
        private readonly Func<BmageImageBuffer, Task> _onImage;
        private readonly Func<Exception, Task>? _onError;
        private readonly BmageDecodeOptions? _options;
        private volatile bool _disposed;

        public PasteSubscription(BmageImageLoader loader, Func<BmageImageBuffer, Task> onImage, Func<Exception, Task>? onError, BmageDecodeOptions? options)
        {
            _loader = loader;
            _onImage = onImage;
            _onError = onError;
            _options = options;
            Reference = DotNetObjectReference.Create(this);
        }

        internal DotNetObjectReference<PasteSubscription> Reference { get; }

        public int Id { get; set; }

        /// <summary>
        /// Called with the number of a paste whose image the page holds. The image is streamed out of the page rather
        /// than passed to this call: over a Blazor Server circuit a call's arguments are one message, which the
        /// circuit refuses past 32 KB by default, ending it.
        /// </summary>
        [JSInvokable]
        public async Task OnPaste(int id)
        {
            try
            {
                BmageImageBuffer image;
                using (var pasted = await _loader._interop.InvokeForBytesAsync<ClipboardInfo>("takePasted", CancellationToken.None, id).ConfigureAwait(true))
                {
                    if (!pasted.HasValue || pasted.Bytes.Length == 0) return;
                    image = await _loader.LoadAsync(BmageImageSource.FromBytes(pasted.Bytes.Memory, contentType: pasted.Info!.MimeType), _options).ConfigureAwait(true);
                }

                // Disposed while the image was on its way: whoever listened is gone, and would never dispose it.
                if (_disposed)
                {
                    image.Dispose();
                    return;
                }

                await _onImage(image).ConfigureAwait(true);
            }
            catch (Exception ex) when (_onError is not null)
            {
                await _onError(ex).ConfigureAwait(true);
            }
        }

        [JSInvokable]
        public Task OnPasteRejected(long length)
            => _onError?.Invoke(new BmageImageLimitExceededException(
                $"The pasted image is {length:N0} bytes, larger than the {_loader.MaxSourceBytes:N0} bytes allowed.")) ?? Task.CompletedTask;

        public async ValueTask DisposeAsync()
        {
            _disposed = true;
            if (Id > 0)
            {
                try
                {
                    await _loader._interop.InvokeVoidAsync("stopListeningForPaste", CancellationToken.None, Id).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is JSDisconnectedException or JSException or BmageImageCapabilityException or ObjectDisposedException)
                {
                    // The page is going away, and its listener with it.
                }
                Id = 0;
            }
            Reference.Dispose();
        }
    }

    /// <summary>Fetches and decodes a remote image. Requires the remote server to permit cross-origin reads.</summary>
    private async ValueTask<BmageImageBuffer> LoadFromUrlAsync(BmageImageProcessor processor, string url, bool withCredentials, BmageDecodeOptions options, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.RelativeOrAbsolute, out var uri))
            throw new ArgumentException($"'{url}' is not a valid URL.", nameof(url));
        if (uri.IsAbsoluteUri && uri.Scheme is not ("http" or "https" or "blob" or "data"))
            throw new ArgumentException($"The scheme '{uri.Scheme}' is not allowed for image URLs. Use http, https, blob or data.", nameof(url));
        // Unique to the page, which may be shared by several loaders, even ones on the server and in WebAssembly.
        var fetchId = Guid.NewGuid().ToString("N");
        try
        {
            using var result = await _interop.InvokeForBytesAsync<ClipboardInfo>("fetchImage", cancellationToken, url, withCredentials, MaxSourceBytes, fetchId).ConfigureAwait(false);
            if (!result.HasValue)
                throw new BmageImageLimitExceededException($"'{url}' exceeds the {MaxSourceBytes} byte limit for a single image.");
            if (result.Bytes.Length == 0)
                throw new BmageImageDecodeException($"Fetching '{url}' returned no data.");
            return await processor.DecodeAsync(result.Bytes.Memory, options, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Not awaited: a cancelled load ends at once, whether or not the browser still answers.
            _ = CancelFetchAsync(fetchId);
            throw;
        }
        catch (JSException ex)
        {
            throw new BmageImageDecodeException(
                $"Could not fetch '{url}'. The most common cause is a missing CORS header on the remote server; a browser will not let a page read pixels it cannot access. The browser reported: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Has the browser stop a download nobody waits for any more, or drop it when it is complete: the answer to a
    /// cancelled call never reaches .NET, and with it the handle that would release the file.
    /// </summary>
    private async Task CancelFetchAsync(string fetchId)
    {
        // Without the module nothing was fetched.
        if (!_interop.IsLoaded) return;
        try
        {
            await _interop.InvokeVoidAsync("cancelFetch", CancellationToken.None, fetchId).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The page is going away, and the download with it, or its cached module is older than this package.
        }
    }

    private sealed class ClipboardInfo
    {
        [JsonPropertyName("mimeType")] public string? MimeType { get; set; }
        [JsonPropertyName("byteLength")] public long ByteLength { get; set; }

        /// <summary>Set when the clipboard's image was past the source limit and left unread; <see cref="Size"/> is then its length.</summary>
        [JsonPropertyName("tooLarge")] public bool TooLarge { get; set; }
        [JsonPropertyName("size")] public long Size { get; set; }
    }
}
