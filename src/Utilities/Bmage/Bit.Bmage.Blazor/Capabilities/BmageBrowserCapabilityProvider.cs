using System.Text.Json.Serialization;
using Microsoft.JSInterop;

namespace Bit.Bmage;

/// <summary>
/// Detects what the current browser can do by actually exercising it: encoding a one pixel image in each candidate
/// format, decoding a tiny probe image, and finding the real canvas size limit. Feature strings and user agents lie;
/// these probes do not.
/// </summary>
/// <remarks>
/// The result is cached for the lifetime of the provider because it cannot change without a page reload. Detection
/// costs a handful of milliseconds and runs once.
/// </remarks>
public sealed class BmageBrowserCapabilityProvider : IBmageImageCapabilityProvider
{
    private readonly BmageBrowserImageInterop _interop;
    private readonly IJSRuntime _jsRuntime;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private BmageImageCapabilities? _cached;

    public BmageBrowserCapabilityProvider(BmageBrowserImageInterop interop, IJSRuntime jsRuntime)
    {
        _interop = interop ?? throw new ArgumentNullException(nameof(interop));
        _jsRuntime = jsRuntime ?? throw new ArgumentNullException(nameof(jsRuntime));
    }

    /// <summary>The detected capabilities, or null before the first successful detection.</summary>
    public BmageImageCapabilities? Cached => _cached;

    /// <summary>
    /// Detects capabilities, caching the result. When the browser is not reachable (prerendering, a server render pass, or
    /// a connection that dropped before it answered) this returns the managed capability set rather than
    /// throwing, so calling code can render something sane.
    /// </summary>
    public async ValueTask<BmageImageCapabilities> GetAsync(CancellationToken cancellationToken = default)
    {
        if (_cached is { } cached) return cached;
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_cached is { } existing) return existing;
            BmageImageCapabilities result;
            using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limited.CancelAfter(_interop.AnswerTimeout);
            try
            {
                var raw = await _interop.InvokeAsync<BrowserCapabilityReport>("getCapabilities", limited.Token).ConfigureAwait(false);
                result = Translate(raw);
            }
            catch (Exception ex) when (ex is BmageImageCapabilityException or JSException or InvalidOperationException or JSDisconnectedException
                || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                // No browser available yet, or its answer was lost with the connection. Report the managed baseline and
                // try again next time.
                return BmageImageCapabilities.Managed with { Environment = BmageImageEnvironment.Prerendering };
            }
            _cached = result;
            return result;
        }
        finally
        {
            _lock.Release();
        }
    }

    private BmageImageCapabilities Translate(BrowserCapabilityReport report)
    {
        var decodable = new HashSet<BmageImageFormat>();
        var encodable = new HashSet<BmageImageFormat>();
        // Every browser that runs Blazor decodes these; the probes confirm the rest.
        decodable.Add(BmageImageFormat.Png);
        decodable.Add(BmageImageFormat.Jpeg);
        decodable.Add(BmageImageFormat.Bmp);
        foreach (var mime in report.DecodableMimeTypes ?? [])
        {
            var format = BmageImageFormats.FromMimeType(mime);
            if (format != BmageImageFormat.Unknown) decodable.Add(format);
        }
        foreach (var mime in report.EncodableMimeTypes ?? [])
        {
            var format = BmageImageFormats.FromMimeType(mime);
            if (format != BmageImageFormat.Unknown) encodable.Add(format);
        }
        // What the browser lacks, the managed codecs may still cover: AVIF decoding on a browser that cannot read it, BMP
        // encoding, and, where they run on a server, WebP on a browser that cannot write it, such as Safari. In WebAssembly
        // they would run on the UI thread, many times slower than the canvas, so a format only they write is not offered
        // there, and a choice such as EncodeWithFallbackAsync's falls to one the canvas writes. Asked for anyway, it works.
        // BMP, GIF and ICO are offered all the same: no canvas writes GIF or ICO, so the managed encoders are the only
        // way to them, and BMP and ICO cost next to nothing to write.
        var environment = OperatingSystem.IsBrowser() ? BmageImageEnvironment.BrowserWebAssembly : BmageImageEnvironment.BrowserServer;
        var nativeDecodable = decodable.ToHashSet();
        var nativeEncodable = encodable.ToHashSet();
        decodable.UnionWith(BmageImageCapabilities.ManagedDecodableFormats);
        if (environment == BmageImageEnvironment.BrowserWebAssembly) encodable.UnionWith(BmageImageCapabilities.ManagedOnlyEncodableFormats);
        else encodable.UnionWith(BmageImageCapabilities.ManagedEncodableFormats);

        var maxDimension = report.MaxCanvasDimension > 0 ? report.MaxCanvasDimension : 4096;
        return new BmageImageCapabilities
        {
            Environment = environment,
            DecodableFormats = decodable,
            EncodableFormats = encodable,
            NativeDecodableFormats = nativeDecodable,
            NativeEncodableFormats = nativeEncodable,
            SupportsOffscreenCanvas = report.SupportsOffscreenCanvas,
            SupportsWebWorkers = report.SupportsWebWorkers,
            SupportsImageBitmap = report.SupportsImageBitmap,
            SupportsWebCodecs = report.SupportsWebCodecs,
            SupportsClipboardRead = report.SupportsClipboardRead,
            SupportsClipboardWrite = report.SupportsClipboardWrite,
            SupportsFileSystemAccess = report.SupportsFileSystemAccess,
            SupportsCamera = report.SupportsCamera,
            SupportsWasmSimd = environment == BmageImageEnvironment.BrowserWebAssembly && System.Numerics.Vector.IsHardwareAccelerated,
            SupportsWasmThreads = environment == BmageImageEnvironment.BrowserWebAssembly && System.Environment.ProcessorCount > 1,
            DevicePixelRatio = report.DevicePixelRatio > 0 ? report.DevicePixelRatio : 1,
            HardwareConcurrency = report.HardwareConcurrency,
            DeviceMemoryGb = report.DeviceMemoryGb,
            MaxCanvasDimension = maxDimension,
            // Square of the edge unless the probe found a tighter area cap (iOS Safari).
            MaxCanvasArea = report.MaxCanvasArea > 0 ? Math.Min(report.MaxCanvasArea, (long)maxDimension * maxDimension) : (long)maxDimension * maxDimension,
        };
    }

    /// <summary>Clears the cache so the next call re-probes. Useful after a display or permission change.</summary>
    public void Invalidate() => _cached = null;

    private sealed class BrowserCapabilityReport
    {
        [JsonPropertyName("encodableMimeTypes")] public string[]? EncodableMimeTypes { get; set; }
        [JsonPropertyName("decodableMimeTypes")] public string[]? DecodableMimeTypes { get; set; }
        [JsonPropertyName("supportsOffscreenCanvas")] public bool SupportsOffscreenCanvas { get; set; }
        [JsonPropertyName("supportsWebWorkers")] public bool SupportsWebWorkers { get; set; }
        [JsonPropertyName("supportsImageBitmap")] public bool SupportsImageBitmap { get; set; }
        [JsonPropertyName("supportsWebCodecs")] public bool SupportsWebCodecs { get; set; }
        [JsonPropertyName("supportsClipboardRead")] public bool SupportsClipboardRead { get; set; }
        [JsonPropertyName("supportsClipboardWrite")] public bool SupportsClipboardWrite { get; set; }
        [JsonPropertyName("supportsFileSystemAccess")] public bool SupportsFileSystemAccess { get; set; }
        [JsonPropertyName("supportsCamera")] public bool SupportsCamera { get; set; }
        [JsonPropertyName("devicePixelRatio")] public double DevicePixelRatio { get; set; }
        [JsonPropertyName("hardwareConcurrency")] public int? HardwareConcurrency { get; set; }
        [JsonPropertyName("deviceMemoryGb")] public double? DeviceMemoryGb { get; set; }
        [JsonPropertyName("maxCanvasDimension")] public int MaxCanvasDimension { get; set; }
        [JsonPropertyName("maxCanvasArea")] public long MaxCanvasArea { get; set; }
    }
}
