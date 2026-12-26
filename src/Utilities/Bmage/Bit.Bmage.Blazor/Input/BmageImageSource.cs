using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components.Forms;

namespace Bit.Bmage;

/// <summary>
/// Where an image comes from. Covers every practical browser source so developers never have to convert to base64 or
/// write their own file plumbing.
/// </summary>
/// <example>
/// <code>
/// // From a file input
/// var source = BmageImageSource.FromBrowserFile(file);
/// // From a URL (subject to CORS)
/// var source = BmageImageSource.FromUrl("https://example.com/photo.jpg");
/// using var image = await loader.LoadAsync(source);
/// </code>
/// </example>
public abstract class BmageImageSource
{
    /// <summary>The original file name, when the source has one.</summary>
    public string? FileName { get; protected init; }

    /// <summary>The declared content type, when known. Never trusted for format detection; magic bytes win.</summary>
    public string? ContentType { get; protected init; }

    /// <summary>Size in bytes when known before reading.</summary>
    public long? Length { get; protected init; }

    /// <summary>Reads the encoded bytes. The returned buffer is pooled; dispose it when done.</summary>
    public abstract ValueTask<BmagePooledBuffer> ReadAsync(long maxBytes, CancellationToken cancellationToken = default);

    /// <summary>Wraps an <see cref="IBrowserFile"/> from an <c>InputFile</c> component or a drop zone.</summary>
    public static BmageImageSource FromBrowserFile(IBrowserFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return new BrowserFileSource(file);
    }

    /// <summary>Wraps raw encoded bytes already in memory.</summary>
    public static BmageImageSource FromBytes(ReadOnlyMemory<byte> bytes, string? fileName = null, string? contentType = null)
        => new MemorySource(bytes, fileName, contentType);

    /// <summary>
    /// Wraps a stream, which is read once, from its current position. Disposing it is up to the caller, but Bmage closes a
    /// stream that cannot seek, such as a picked file's, when its load is refused, cancelled or fails part-way.
    /// </summary>
    /// <remarks>
    /// On Blazor Server the browser starts sending a file as soon as <see cref="IBrowserFile.OpenReadStream"/> is called,
    /// and the circuit waits for it to be read. Load such a stream before any other JavaScript interop, and open one at a
    /// time: load streams that are already open one by one, or give <see cref="BmageImageLoader.LoadManyAsync"/> a
    /// sequence that opens each as it is reached, such as a <c>Select</c> over the files, and not a list of open streams.
    /// <see cref="FromBrowserFile"/> opens the file only when it is read, so it needs no such care.
    /// </remarks>
    /// <param name="stream">The encoded image.</param>
    /// <param name="fileName">The original file name, when known.</param>
    /// <param name="contentType">The declared content type, when known.</param>
    /// <param name="length">
    /// How many bytes the stream has left, when known. One past the size limit is refused before anything is read. Left
    /// out, it is taken from a stream that can seek.
    /// </param>
    public static BmageImageSource FromStream(Stream stream, string? fileName = null, string? contentType = null, long? length = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return new StreamSource(stream, fileName, contentType, length);
    }

    /// <summary>
    /// References a remote URL. The browser fetches it, so the server must allow cross-origin reads; otherwise the load
    /// fails with a clear message rather than a tainted canvas.
    /// </summary>
    public static BmageImageSource FromUrl(string url, bool withCredentials = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return new UrlSource(url, withCredentials);
    }

    /// <summary>Parses a <c>data:</c> URL. Provided for compatibility; prefer the byte or file sources.</summary>
    public static BmageImageSource FromDataUrl(string dataUrl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataUrl);
        const string prefix = "data:";
        if (!dataUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Not a data URL.", nameof(dataUrl));
        var comma = dataUrl.IndexOf(',');
        if (comma < 0) throw new ArgumentException("Malformed data URL: no comma separator.", nameof(dataUrl));
        var header = dataUrl[prefix.Length..comma];
        var payload = dataUrl[(comma + 1)..];
        var isBase64 = header.EndsWith(";base64", StringComparison.OrdinalIgnoreCase);
        var contentType = isBase64 ? header[..^7] : header;
        byte[] bytes;
        try
        {
            bytes = isBase64 ? DecodeBase64(payload) : DecodePercent(payload);
        }
        catch (FormatException ex)
        {
            throw new ArgumentException("The data URL payload is not valid base64.", nameof(dataUrl), ex);
        }
        return new MemorySource(bytes, null, string.IsNullOrWhiteSpace(contentType) ? null : contentType);
    }

    /// <summary>Decodes base64 as browsers do in a data URL: it may be percent-encoded, and its padding may be missing.</summary>
    private static byte[] DecodeBase64(string payload)
    {
        if (payload.Contains('%')) payload = Encoding.Latin1.GetString(DecodePercent(payload));
        var length = payload.Count(c => !char.IsWhiteSpace(c));
        return Convert.FromBase64String((length % 4) switch { 2 => payload + "==", 3 => payload + "=", _ => payload });
    }

    /// <summary>
    /// Decodes percent-encoded text into the bytes it stands for. They are an image rather than text, so they are never
    /// read as UTF-8 on the way, which would replace most of them. A percent sign without two hex digits stands for itself.
    /// </summary>
    private static byte[] DecodePercent(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var length = 0;
        for (var i = 0; i < bytes.Length; i++)
        {
            var value = bytes[i];
            if (value == '%' && i + 2 < bytes.Length && byte.TryParse(bytes.AsSpan(i + 1, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var decoded))
            {
                value = decoded;
                i += 2;
            }
            bytes[length++] = value;
        }
        return bytes[..length];
    }

    private sealed class BrowserFileSource : BmageImageSource
    {
        private readonly IBrowserFile _file;

        public BrowserFileSource(IBrowserFile file)
        {
            _file = file;
            FileName = file.Name;
            ContentType = file.ContentType;
            Length = file.Size;
        }

        public override async ValueTask<BmagePooledBuffer> ReadAsync(long maxBytes, CancellationToken cancellationToken = default)
        {
            if (_file.Size > maxBytes)
                throw new BmageImageLimitExceededException($"'{_file.Name}' is {_file.Size} bytes, which exceeds the {maxBytes} byte limit for a single image.");
            await using var stream = _file.OpenReadStream(maxBytes, cancellationToken);
            // Back to the caller's context, so the stream is closed where it was opened: Blazor Server keeps the open
            // streams of a circuit in a table only the renderer's thread may touch.
            return await BmagePooledBuffer.ReadAllAsync(stream, (int)Math.Min(_file.Size, int.MaxValue), maxBytes, cancellationToken).ConfigureAwait(true);
        }
    }

    private sealed class MemorySource : BmageImageSource
    {
        private readonly ReadOnlyMemory<byte> _bytes;

        public MemorySource(ReadOnlyMemory<byte> bytes, string? fileName, string? contentType)
        {
            _bytes = bytes;
            FileName = fileName;
            ContentType = contentType;
            Length = bytes.Length;
        }

        public override ValueTask<BmagePooledBuffer> ReadAsync(long maxBytes, CancellationToken cancellationToken = default)
        {
            if (_bytes.Length > maxBytes)
                throw new BmageImageLimitExceededException($"The image is {_bytes.Length} bytes, which exceeds the {maxBytes} byte limit.");
            return new ValueTask<BmagePooledBuffer>(BmagePooledBuffer.CopyOf(_bytes.Span));
        }
    }

    private sealed class StreamSource : BmageImageSource
    {
        private readonly Stream _stream;

        public StreamSource(Stream stream, string? fileName, string? contentType, long? length)
        {
            _stream = stream;
            FileName = fileName;
            ContentType = contentType;
            Length = length ?? (stream.CanSeek ? Math.Max(0, stream.Length - stream.Position) : null);
        }

        public override async ValueTask<BmagePooledBuffer> ReadAsync(long maxBytes, CancellationToken cancellationToken = default)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Length > maxBytes)
                    throw new BmageImageLimitExceededException($"'{FileName ?? "The image"}' is {Length} bytes, which exceeds the {maxBytes} byte limit for a single image.");
                // The caller's context again for the catch, which closes the stream where it was opened.
                return await BmagePooledBuffer.ReadAllAsync(_stream, Length is { } l and <= int.MaxValue ? (int)l : 0, maxBytes, cancellationToken).ConfigureAwait(true);
            }
            catch
            {
                // Over a circuit, the unread rest of a picked file holds back the browser's answer to every later call, so
                // it is closed before anyone hears of the failure and makes one. Nothing else could read on from here
                // either. A stream that can seek holds nothing back, and can still be used.
                if (!_stream.CanSeek) await _stream.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }
    }

    private sealed class UrlSource : BmageImageSource
    {
        public UrlSource(string url, bool withCredentials)
        {
            Url = url;
            WithCredentials = withCredentials;
            FileName = TryGetFileName(url);
        }

        public string Url { get; }
        public bool WithCredentials { get; }

        private static string? TryGetFileName(string url)
        {
            // Neither names a file: one is the image itself, the other an id the browser made up.
            if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || url.StartsWith("blob:", StringComparison.OrdinalIgnoreCase)) return null;
            // Outside Windows a path such as "/photos/beach.jpg?w=100" parses as an absolute file URI whose name includes
            // the query, so only a URL with a host is taken apart by Uri.
            var path = Uri.TryCreate(url, UriKind.Absolute, out var uri) && !uri.IsFile ? uri.AbsolutePath : url;
            if (path.IndexOfAny(['?', '#']) is >= 0 and var end) path = path[..end];
            // Unescaped first: an escaped separator must not end up in the name.
            var name = Uri.UnescapeDataString(path[(path.LastIndexOf('/') + 1)..]);
            name = name[(name.LastIndexOfAny(['/', '\\']) + 1)..];
            return string.IsNullOrWhiteSpace(name) ? null : name;
        }

        public override ValueTask<BmagePooledBuffer> ReadAsync(long maxBytes, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("A URL source is fetched by the browser. Use BmageImageLoader.LoadAsync, which routes it through JavaScript interop.");
    }

    /// <summary>True when this source must be fetched by the browser rather than read in .NET.</summary>
    internal bool IsRemote => this is UrlSource;

    internal (string Url, bool WithCredentials) GetRemoteRequest()
        => this is UrlSource u ? (u.Url, u.WithCredentials) : throw new InvalidOperationException("Not a remote source.");
}
