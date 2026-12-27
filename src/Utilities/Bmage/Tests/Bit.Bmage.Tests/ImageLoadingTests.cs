using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace Bit.Bmage.Tests;

/// <summary>
/// How images are read before they are decoded: the size limit, the streams a Blazor Server circuit waits for, batches,
/// cancellation, and answers from the browser that never arrive.
/// </summary>
[TestClass]
public sealed class ImageLoadingTests
{
    private static byte[] Png(int width = 12, int height = 9)
    {
        using var image = TestImages.Gradient(width, height);
        return BmagePngEncoder.Encode(image).Data;
    }

    private static BmageImageLoader CreateLoader(IJSObjectReference? module = null, BmageOptions? options = null)
    {
        var interop = new BmageBrowserImageInterop(new Runtime(_ => module ?? new Module()));
        return new BmageImageLoader(new BmageImageProcessorFactory(interop, BmageManagedCapabilityProvider.Instance, options), interop, BmageManagedCapabilityProvider.Instance);
    }

    // ---- The size limit ----

    [TestMethod]
    [DataRow(4096)]
    [DataRow(65536)]
    [DataRow(100_000)]
    public async Task AStreamOfExactlyTheLimitIsRead_AndOneByteMoreIsRefused(int limit)
    {
        var bytes = new byte[limit + 1];
        new Random(1).NextBytes(bytes);

        foreach (var hint in new[] { 0, limit })
        {
            using var read = await BmagePooledBuffer.ReadAllAsync(new ForwardStream(bytes[..limit]), hint, limit);
            CollectionAssert.AreEqual(bytes[..limit], read.Memory.ToArray());
            await Assert.ThrowsExactlyAsync<BmageImageLimitExceededException>(async () => await BmagePooledBuffer.ReadAllAsync(new ForwardStream(bytes), hint, limit));
        }
    }

    [TestMethod]
    [DataRow(4096, 4096)]
    [DataRow(300_000, 0)]
    public async Task WithoutALimitAStreamOfAnyLengthIsRead(int length, int hint)
    {
        var bytes = new byte[length];
        new Random(2).NextBytes(bytes);

        using var read = await BmagePooledBuffer.ReadAllAsync(new ForwardStream(bytes), hint, long.MaxValue);

        CollectionAssert.AreEqual(bytes, read.Memory.ToArray());
    }

    [TestMethod]
    public async Task AStreamDeclaringMoreThanTheLimitIsRefusedBeforeItIsRead()
    {
        var stream = new ForwardStream(Png());

        await Assert.ThrowsExactlyAsync<BmageImageLimitExceededException>(async () => await BmageImageSource.FromStream(stream, length: 1_000_000_000).ReadAsync(1000));

        Assert.AreEqual(0, stream.Reads);
    }

    [TestMethod]
    public async Task OnlyWhatIsLeftOfAStreamCountsTowardsTheLimit()
    {
        var png = Png();
        using var stream = new MemoryStream([.. new byte[5000], .. png]) { Position = 5000 };
        var source = BmageImageSource.FromStream(stream);
        var loader = CreateLoader();
        loader.MaxSourceBytes = png.Length;

        Assert.AreEqual(png.Length, source.Length);
        using var image = await loader.LoadAsync(source);
        Assert.AreEqual(12, image.Width);
    }

    // ---- Streams a circuit waits for ----

    [TestMethod]
    public async Task AStreamWhoseLoadFailsIsClosed_UnlessItCanStillBeUsed()
    {
        var loader = CreateLoader();
        loader.MaxSourceBytes = 50;
        var declared = new ForwardStream(Png());
        var undeclared = new ForwardStream(new byte[200_000]);
        var cancelled = new ForwardStream(Png());
        using var seekable = new MemoryStream(Png());

        await Assert.ThrowsExactlyAsync<BmageImageLimitExceededException>(async () => await loader.LoadAsync(BmageImageSource.FromStream(declared, length: 5000)));
        await Assert.ThrowsExactlyAsync<BmageImageLimitExceededException>(async () => await loader.LoadAsync(BmageImageSource.FromStream(undeclared)));
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await loader.LoadAsync(BmageImageSource.FromStream(cancelled), null, new CancellationToken(true)));
        await Assert.ThrowsExactlyAsync<BmageImageLimitExceededException>(async () => await loader.LoadAsync(BmageImageSource.FromStream(seekable)));

        Assert.IsTrue(declared.Closed);
        Assert.IsTrue(undeclared.Closed);
        Assert.IsTrue(cancelled.Closed);
        Assert.IsTrue(seekable.CanRead, "A stream that can seek holds nothing back, and is the caller's to close.");
    }

    [TestMethod]
    public async Task AStreamThatLoadsIsLeftToTheCaller()
    {
        var stream = new ForwardStream(Png());

        using var image = await CreateLoader().LoadAsync(BmageImageSource.FromStream(stream));

        Assert.IsFalse(stream.Closed);
    }

    [TestMethod]
    public async Task ABatchOpensEachStreamOnceTheOneBeforeItIsRead()
    {
        var files = Enumerable.Range(0, 3).Select(_ => Png()).ToArray();
        ForwardStream? open = null;
        var progress = new List<(int, int)>();
        var sources = files.Select(bytes =>
        {
            Assert.IsTrue(open is null || open.Ended, "A file was opened while the one before it was still unread.");
            return BmageImageSource.FromStream(open = new ForwardStream(bytes));
        });

        var results = await CreateLoader().LoadManyAsync(sources, progress: new Inline<(int, int)>(progress.Add));

        Assert.IsTrue(results.All(r => r.IsSuccess));
        CollectionAssert.AreEqual(new[] { (1, 3), (2, 3), (3, 3) }, progress);
        foreach (var result in results) result.Dispose();
    }

    [TestMethod]
    public async Task ABatchOfUnknownLengthNeverReportsMoreDoneThanThereAre()
    {
        static IEnumerable<BmageImageSource> Sources()
        {
            yield return BmageImageSource.FromBytes(Png());
            yield return BmageImageSource.FromBytes(Png());
        }
        var progress = new List<(int, int)>();

        foreach (var result in await CreateLoader().LoadManyAsync(Sources(), progress: new Inline<(int, int)>(progress.Add))) result.Dispose();

        CollectionAssert.AreEqual(new[] { (1, 1), (2, 2) }, progress);
    }

    [TestMethod]
    public async Task AListMayChangeWhileItLoads()
    {
        var sources = new List<BmageImageSource> { BmageImageSource.FromBytes(Png()), BmageImageSource.FromBytes(Png()) };

        var results = await CreateLoader().LoadManyAsync(sources, progress: new Inline<(int, int)>(_ => sources.Clear()));

        Assert.HasCount(2, results);
        foreach (var result in results) result.Dispose();
    }

    [TestMethod]
    public void EveryPickedFileOfABatchIsOpenedAndClosedOnTheCallersContext()
    {
        // The table in which Blazor Server keeps a circuit's open streams is only safe on the renderer's thread.
        var context = new PumpingContext();
        var files = Enumerable.Range(0, 3).Select(_ => new BrowserFile(Png(), context)).ToArray();

        context.Run(async () =>
        {
            foreach (var result in await CreateLoader().LoadManyAsync(files.Select(BmageImageSource.FromBrowserFile)))
            {
                Assert.IsNull(result.Error);
                result.Dispose();
            }
        });

        foreach (var file in files)
        {
            Assert.IsTrue(file.OpenedOnContext);
            Assert.IsTrue(file.Stream!.ClosedOnContext);
        }
    }

    [TestMethod]
    public void AStreamFromTheBrowserIsOpenedOnTheRenderersContextWhereverTheCallComesFrom()
    {
        var context = new PumpingContext();
        var opened = new List<bool>();
        var module = new Module(identifier => identifier == "fetchImage" ? new Handle(Png(), () => opened.Add(SynchronizationContext.Current == context)) : null);

        context.Run(async () =>
        {
            var loader = CreateLoader(module);
            using var onIt = await loader.LoadAsync(BmageImageSource.FromUrl("https://photos.example/a.png"));
            using var offIt = await Task.Run(async () => await loader.LoadAsync(BmageImageSource.FromUrl("https://photos.example/b.png")));
        });

        CollectionAssert.AreEqual(new[] { true, true }, opened);
    }

    // ---- Failures and cancellation in a batch ----

    [TestMethod]
    public async Task ASourceThatTimesOutByItselfFailsAlone()
    {
        var sources = new[]
        {
            BmageImageSource.FromBytes(Png()),
            BmageImageSource.FromStream(new ForwardStream(Png()) { Failure = new TaskCanceledException("The download timed out.") }),
            BmageImageSource.FromBytes(Png()),
        };

        var results = await CreateLoader().LoadManyAsync(sources);

        CollectionAssert.AreEqual(new[] { true, false, true }, results.Select(r => r.IsSuccess).ToArray());
        Assert.IsInstanceOfType<TaskCanceledException>(results[1].Error);
        foreach (var result in results) result.Dispose();
    }

    [TestMethod]
    public async Task ABatchThatEndsEarlyReturnsWhatItLoaded()
    {
        var budget = new BmageBudgetedPixelAllocator(64L * 1024 * 1024);
        var loader = CreateLoader(options: new BmageOptions { Allocator = budget });
        var sources = Enumerable.Range(0, 5).Select(_ => BmageImageSource.FromBytes(Png())).ToArray();
        using var cancel = new CancellationTokenSource();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await loader.LoadManyAsync(sources, progress: new Inline<(int Completed, int)>(p => { if (p.Completed == 3) cancel.Cancel(); }), cancellationToken: cancel.Token));
        Assert.AreEqual(0, budget.CurrentBytes, "Cancelled between two files.");

        await Assert.ThrowsExactlyAsync<NotSupportedException>(async () =>
            await loader.LoadManyAsync(sources, progress: new Inline<(int, int)>(_ => throw new NotSupportedException())));
        Assert.AreEqual(0, budget.CurrentBytes, "The progress callback threw.");
    }

    [TestMethod]
    public async Task ACancelledUrlLoadStopsItsDownload_AndOneThatEndsByItselfDoesNot()
    {
        var calls = new ConcurrentQueue<(string Identifier, object?[]? Args)>();
        using var cancel = new CancellationTokenSource();
        var module = new Module(identifier =>
        {
            if (identifier != "fetchImage") return null;
            cancel.Cancel();
            throw new TaskCanceledException();
        }, calls);

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await CreateLoader(module).LoadAsync(BmageImageSource.FromUrl("https://photos.example/a.png"), null, cancel.Token));

        var id = calls.Single(c => c.Identifier == "fetchImage").Args![3];
        Assert.IsNotNull(id);
        Assert.AreEqual(id, calls.Single(c => c.Identifier == "cancelFetch").Args![0]);

        calls.Clear();
        using var image = await CreateLoader(new Module(i => i == "fetchImage" ? new Handle(Png()) : null, calls)).LoadAsync(BmageImageSource.FromUrl("https://photos.example/a.png"));
        Assert.IsFalse(calls.Any(c => c.Identifier == "cancelFetch"));
    }

    // ---- Answers that never arrive ----

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    [DataRow("import")]
    [DataRow("getCapabilities")]
    public async Task AnAnswerLostWithTheConnectionHoldsUpNoLaterLoad(string lost)
    {
        var drop = true;
        var module = new Module(identifier => identifier == "getCapabilities" && drop && lost == identifier ? Module.NoAnswer : null);
        var interop = new BmageBrowserImageInterop(new Runtime(_ => drop && lost == "import" ? null : module)) { AnswerTimeout = TimeSpan.FromMilliseconds(200) };
        var capabilities = new BmageBrowserCapabilityProvider(interop, new Runtime(_ => module));
        var loader = new BmageImageLoader(new BmageImageProcessorFactory(interop, capabilities), interop, capabilities);

        // Bytes in memory need nothing from the browser, so the load goes on without it.
        using (var first = await loader.LoadAsync(Png())) Assert.AreEqual(12, first.Width);
        Assert.IsNull(capabilities.Cached, "What a browser that never answered can do was taken as known.");
        if (lost == "import")
        {
            var error = await Assert.ThrowsExactlyAsync<BmageImageCapabilityException>(async () => await interop.GetModuleAsync());
            StringAssert.Contains(error.Message, "did not answer");
        }

        drop = false;
        using var second = await loader.LoadAsync(Png());
        Assert.AreEqual(12, second.Width);
        Assert.IsTrue(interop.IsLoaded);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task TheCallersOwnCancellationIsStillACancellation()
    {
        var interop = new BmageBrowserImageInterop(new Runtime(_ => null));
        var capabilities = new BmageBrowserCapabilityProvider(interop, new Runtime(_ => null));
        using var cancel = new CancellationTokenSource(100);

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await interop.GetModuleAsync(cancel.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await capabilities.GetAsync(cancel.Token));
    }

    // ---- Nobody left to own the image ----

    [TestMethod]
    public async Task AnImagePastedAsTheListenerLeavesIsDisposed()
    {
        var budget = new BmageBudgetedPixelAllocator(64L * 1024 * 1024);
        BmageImageLoader.PasteSubscription? subscription = null;
        var leave = false;
        var module = new Module(identifier =>
        {
            if (identifier != "takePasted") return null;
            // The listener goes away while the image is on its way.
            if (leave) subscription!.DisposeAsync().AsTask().GetAwaiter().GetResult();
            return new Handle(Png());
        });
        var received = 0;
        var loader = CreateLoader(module, new BmageOptions { Allocator = budget });
        subscription = new BmageImageLoader.PasteSubscription(loader, image => { received++; image.Dispose(); return Task.CompletedTask; }, null, null);

        await subscription.OnPaste(1);
        Assert.AreEqual(1, received);
        leave = true;
        await subscription.OnPaste(2);

        Assert.AreEqual(1, received);
        Assert.AreEqual(0, budget.CurrentBytes);
    }

    [TestMethod]
    public async Task AnImageThatArrivesAfterTheEditorIsClosedIsDisposed_UnlessItIsTheCallers()
    {
        var budget = new BmageBudgetedPixelAllocator(64L * 1024 * 1024);
        var editor = new BmageEditor();
        await editor.DisposeAsync();
        var given = BmageImageBuffer.Create(20, 10, allocator: budget);
        using var lent = BmageImageBuffer.Create(20, 10);

        await editor.LoadImageAsync(given);
        await editor.LoadImageAsync(lent, takeOwnership: false);

        Assert.AreEqual(0, budget.CurrentBytes);
        Assert.IsNull(editor.Session);
        Assert.AreEqual(200, lent.Pixels.Length);
    }

    [TestMethod]
    public async Task ALayerAddedToAnEmptyEditorStillHasItsStreamRead()
    {
        var activator = new CapturingActivator();
        await using var services = new ServiceCollection().AddSingleton<IJSRuntime>(new Runtime(_ => new Module())).AddSingleton<IComponentActivator>(activator)
            .AddBitBmageServices().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        var stream = new ForwardStream(Png());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<BmageEditor>();
            await activator.Editor!.AddImageLayerAsync(BmageImageSource.FromStream(stream));
        });

        Assert.IsTrue(stream.Ended);
    }

    // ---- Names and data URLs ----

    [TestMethod]
    [DataRow("photos/beach.jpg?w=100", "beach.jpg")]
    [DataRow("/photos/beach.jpg?from=/a/b.png#top", "beach.jpg")]
    [DataRow("https://example.com/my%20photo.jpg", "my photo.jpg")]
    [DataRow("https://example.com/a/beach.jpg?path=/x/y", "beach.jpg")]
    [DataRow("https://example.com/up%2F..%2Fbeach.jpg", "beach.jpg")]
    [DataRow("https://example.com/", null)]
    [DataRow("https://example.com", null)]
    [DataRow("https://example.com/photos/", null)]
    [DataRow("data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7", null)]
    [DataRow("blob:https://example.com/3f0c7a52-0f5e-4d5b-9b57-0d3c5d3a7f11", null)]
    public void AUrlNamesTheFileItEndsWith(string url, string? expected)
        => Assert.AreEqual(expected, BmageImageSource.FromUrl(url).FileName);

    [TestMethod]
    public async Task ADataUrlIsReadAsBrowsersReadIt()
    {
        // One byte more than a multiple of three, so its base64 is padded, and it has the "+" and "/" that get escaped.
        byte[] bytes = [.. Png(), 0xFB, 0xFF, 0xBF];
        while (bytes.Length % 3 != 1) bytes = [.. bytes, 0xFF];
        var base64 = Convert.ToBase64String(bytes);
        var percent = string.Concat(bytes.Select(b => $"%{b:x2}"));

        foreach (var payload in new[] { ";base64," + base64, ";base64," + base64.TrimEnd('='), ";base64," + Uri.EscapeDataString(base64), "," + percent })
        {
            using var read = await BmageImageSource.FromDataUrl("data:image/png" + payload).ReadAsync(long.MaxValue);
            CollectionAssert.AreEqual(bytes, read.Memory.ToArray(), payload[..12]);
        }

        using var text = await BmageImageSource.FromDataUrl("data:,100%25 é%zz%4").ReadAsync(1000);
        Assert.AreEqual("100% é%zz%4", Encoding.UTF8.GetString(text.Span));
        Assert.ThrowsExactly<ArgumentException>(() => BmageImageSource.FromDataUrl("data:image/png;base64,abcde"));
        Assert.ThrowsExactly<ArgumentException>(() => BmageImageSource.FromDataUrl("data:image/png;base64,ab!d"));
    }

    // ---- Stand-ins ----

    /// <summary>A stream that cannot seek and gives its bytes in chunks, off the caller's thread, as a picked file's does.</summary>
    private sealed class ForwardStream(byte[] bytes, SynchronizationContext? context = null) : Stream
    {
        private int _position;
        public int Reads { get; private set; }
        public bool Ended { get; private set; }
        public bool Closed { get; private set; }
        public bool ClosedOnContext { get; private set; }
        public Exception? Failure { get; init; }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Reads++;
            await Task.Delay(1, cancellationToken).ConfigureAwait(false);
            if (Failure is not null) throw Failure;
            var count = Math.Min(Math.Min(buffer.Length, 32 * 1024), bytes.Length - _position);
            bytes.AsMemory(_position, count).CopyTo(buffer);
            _position += count;
            if (count == 0) Ended = true;
            return count;
        }

        protected override void Dispose(bool disposing)
        {
            Closed = true;
            ClosedOnContext = context is not null && SynchronizationContext.Current == context;
        }

        public override bool CanRead => !Closed;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class BrowserFile(byte[] bytes, SynchronizationContext context) : IBrowserFile
    {
        public string Name => "photo.png";
        public DateTimeOffset LastModified => default;
        public long Size => bytes.Length;
        public string ContentType => "image/png";
        public bool OpenedOnContext { get; private set; }
        public ForwardStream? Stream { get; private set; }

        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
        {
            OpenedOnContext = SynchronizationContext.Current == context;
            return Stream = new ForwardStream(bytes, context);
        }
    }

    /// <summary>Runs everything posted to it on one thread, as a renderer's context does.</summary>
    private sealed class PumpingContext : SynchronizationContext
    {
        private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _work = [];

        public override void Post(SendOrPostCallback d, object? state) => _work.Add((d, state));

        public void Run(Func<Task> action)
        {
            var previous = Current;
            SetSynchronizationContext(this);
            try
            {
                var task = action();
                task.ContinueWith(_ => _work.CompleteAdding(), TaskScheduler.Default);
                foreach (var (callback, state) in _work.GetConsumingEnumerable()) callback(state);
                task.GetAwaiter().GetResult();
            }
            finally
            {
                SetSynchronizationContext(previous);
            }
        }
    }

    /// <summary>A runtime that imports what it is given; null is an answer that never comes.</summary>
    private sealed class Runtime(Func<string, IJSObjectReference?> import) : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);
        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (import(identifier) is { } module) return (TValue)module;
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException();
        }
    }

    private sealed class Module(Func<string, object?>? respond = null, ConcurrentQueue<(string, object?[]?)>? calls = null) : IJSObjectReference
    {
        public static readonly object NoAnswer = new();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);
        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            calls?.Enqueue((identifier, args));
            var answer = respond?.Invoke(identifier);
            if (ReferenceEquals(answer, NoAnswer)) await Task.Delay(Timeout.Infinite, cancellationToken);
            if (answer is TValue value) return value;
            // The report of a browser that can do nothing beyond the basics.
            return identifier == "getCapabilities" ? (TValue)RuntimeHelpers.GetUninitializedObject(typeof(TValue)) : default!;
        }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class Handle(byte[] bytes, Action? opened = null) : IJSObjectReference, IJSStreamReference
    {
        public long Length => bytes.Length;
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromResult(identifier switch
        {
            "info" => (TValue)RuntimeHelpers.GetUninitializedObject(typeof(TValue)),
            "bytes" => (TValue)(object)this,
            _ => default!,
        });
        public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
        {
            opened?.Invoke();
            return ValueTask.FromResult<Stream>(new ForwardStream(bytes));
        }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class CapturingActivator : IComponentActivator
    {
        public BmageEditor? Editor { get; private set; }
        public IComponent CreateInstance(Type componentType)
        {
            var component = (IComponent)Activator.CreateInstance(componentType)!;
            if (component is BmageEditor editor) Editor = editor;
            return component;
        }
    }

    private sealed class Inline<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}
