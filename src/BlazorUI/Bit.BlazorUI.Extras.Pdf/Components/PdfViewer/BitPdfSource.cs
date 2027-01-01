namespace Bit.BlazorUI;

/// <summary>
/// Identifies where a PDF document is loaded from. A source is either a byte
/// buffer already in memory, a URL, or a factory opening a seekable stream.
/// </summary>
public sealed class BitPdfSource
{
    /// <summary>Raw document bytes, when the source is an in-memory buffer.</summary>
    public byte[]? Bytes { get; private init; }

    /// <summary>The URL to fetch the document from, when the source is remote.</summary>
    public string? Url { get; private init; }

    /// <summary>An optional display name (e.g. the original file name).</summary>
    public string? FileName { get; private init; }

    /// <summary>The password to open an encrypted document, if known up front.</summary>
    public string? Password { get; private init; }

    /// <summary>
    /// Extra HTTP request headers sent when the document is fetched from
    /// <see cref="Url"/> - an <c>Authorization</c> header, for instance. Ignored for
    /// an in-memory source.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Headers { get; private init; }

    /// <summary><c>true</c> when this source carries an in-memory byte buffer.</summary>
    public bool IsBytes => Bytes is not null;

    internal Func<CancellationToken, Task<Stream>>? StreamFactory { get; private init; }

    internal BitPdfRangeLoadingOptions? RangeLoading { get; private init; }

    private BitPdfSource() { }

    // Whether two sources open the same document: the same source, or two in-memory ones over the same buffer under the same
    // name and password - what markup building its source as it renders hands the viewer on every render
    // (BitPdfSource.FromBytes(context.Bytes, ...) in a BitFileManager's PdfPreviewTemplate), which must not open the
    // document again for it. The buffer is compared by reference, never read.
    internal static bool SameDocument(BitPdfSource? a, BitPdfSource? b)
        => ReferenceEquals(a, b)
           || (a is { Bytes: { } bytes, StreamFactory: null, RangeLoading: null } && b is { StreamFactory: null, RangeLoading: null }
               && ReferenceEquals(bytes, b.Bytes) && a.FileName == b.FileName && a.Password == b.Password);

    private BitPdfSource With(Action<Builder> configure)
    {
        var builder = new Builder { Bytes = Bytes, Url = Url, FileName = FileName, Password = Password, Headers = Headers, StreamFactory = StreamFactory, RangeLoading = RangeLoading };
        configure(builder);
        return new BitPdfSource
        {
            Bytes = builder.Bytes,
            Url = builder.Url,
            FileName = builder.FileName,
            Password = builder.Password,
            Headers = builder.Headers,
            StreamFactory = builder.StreamFactory,
            RangeLoading = builder.RangeLoading,
        };
    }

    private sealed class Builder
    {
        public Func<CancellationToken, Task<Stream>>? StreamFactory { get; set; }
        public BitPdfRangeLoadingOptions? RangeLoading { get; set; }
        public byte[]? Bytes { get; set; }
        public string? Url { get; set; }
        public string? FileName { get; set; }
        public string? Password { get; set; }
        public IReadOnlyDictionary<string, string>? Headers { get; set; }
    }

    /// <summary>Returns a copy of this source that carries <paramref name="password"/>.</summary>
    public BitPdfSource WithPassword(string? password) => With(b => b.Password = password);

    /// <summary>Returns a copy of this source that carries <paramref name="fileName"/>.</summary>
    public BitPdfSource WithFileName(string? fileName) => With(b => b.FileName = fileName);

    /// <summary>
    /// Returns a copy of this source whose fetch sends <paramref name="headers"/>.
    /// Only meaningful for a URL source.
    /// </summary>
    public BitPdfSource WithHeaders(IReadOnlyDictionary<string, string>? headers)
        => With(b => b.Headers = headers);

    /// <summary>Returns a copy of this source which loads remote PDF bytes on
    /// demand using validated HTTP Range requests. Only affects a URL source.
    /// Null options use the defaults; the buffered default is otherwise unchanged.</summary>
    /// <remarks>Keep this source in a field. The endpoint must support byte ranges,
    /// consistent lengths and a stable strong ETag. Cross-origin WASM requests need
    /// exposed Content-Range/ETag headers and preflight permission for Range,
    /// If-Range and authentication headers. HTTP compression is unsupported.
    /// Validated linearization page/shared-object hints guide bounded prefetching;
    /// unusable hints use ordinary Range reads. Distant page-tree metadata reads
    /// may combine nearby chunks to reduce network round trips. Navigation relies
    /// on correct page-tree Count values; use buffered loading for malformed page
    /// trees that require a complete traversal to recover their page order.
    /// Unsupported delivery falls back to buffered loading before publication,
    /// subject to MaxFallbackSize. Later failures never silently replace the document.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The chunk/cache size or fallback cap is invalid.</exception>
    public BitPdfSource WithRangeLoading(BitPdfRangeLoadingOptions? options = null)
    {
        options ??= new();
        options.Validate();
        return With(b => b.RangeLoading = options);
    }

    /// <summary>
    /// Opens a readable, seekable stream on demand, without buffering the complete PDF.
    /// The viewer owns each returned stream and disposes it when its load ends.
    /// </summary>
    /// <remarks>
    /// Return a fresh stream for each invocation. Its initial position is the PDF
    /// origin; its remaining length must fit Int32. Bytes and length must remain
    /// unchanged while open, and the stream must support synchronous reads. External
    /// concurrent use is unsupported. Password retries reuse the same stream.
    /// On a server the factory and stream work run off the circuit. The factory
    /// receives cancellation when its load is superseded or the viewer is disposed.
    /// There is no leaveOpen option; a caller needing different ownership can
    /// return a non-disposing wrapper. Same-length content changes cannot be detected.
    /// Keep this source in a field: source identity is by reference. Prerendering
    /// and interactive rendering each open their own stream. The stream-backed
    /// Document and its raw streams are valid only while that viewer load is active.
    /// This source is intended for files/server blobs, not IBrowserFile uploads;
    /// the viewer's upload path continues using FromStreamAsync snapshots. This
    /// does not provide HTTP Range loading or asynchronous browser network reads.
    /// Decoded resources and cached decrypted stream buffers are outside the
    /// raw-byte cache budget.
    /// The viewer serializes byte copies with rendering and asynchronous helpers.
    /// Await a browser copy before accessing Document or its raw streams directly.
    /// </remarks>
    public static BitPdfSource FromStreamFactory(Func<CancellationToken, Task<Stream>> streamFactory, string? fileName = null)
        => new() { StreamFactory = streamFactory ?? throw new ArgumentNullException(nameof(streamFactory)), FileName = fileName };

    /// <summary>Creates a source from an in-memory byte buffer.</summary>
    public static BitPdfSource FromBytes(byte[] bytes, string? fileName = null)
        => new() { Bytes = bytes ?? throw new ArgumentNullException(nameof(bytes)), FileName = fileName };

    /// <summary>
    /// Creates an in-memory source from a base64-encoded document - the shape a
    /// document arrives in from a JSON API, a data URI or a database text column.
    /// A <c>data:application/pdf;base64,</c> prefix is accepted and stripped.
    /// </summary>
    public static BitPdfSource FromBase64(string base64, string? fileName = null)
    {
        ArgumentNullException.ThrowIfNull(base64);

        // A data URI carries the payload after the comma; a bare base64 string has none.
        int comma = base64.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ? base64.IndexOf(',') : -1;
        string payload = comma >= 0 ? base64[(comma + 1)..] : base64;
        return FromBytes(Convert.FromBase64String(payload.Trim()), fileName);
    }

    /// <summary>Creates a source that will be fetched from <paramref name="url"/>.</summary>
    public static BitPdfSource FromUrl(string url, string? fileName = null)
        => new() { Url = url ?? throw new ArgumentNullException(nameof(url)), FileName = fileName };

    /// <summary>
    /// Reads <paramref name="stream"/> to the end and creates an in-memory source
    /// from it - the shape an upload, a database blob or an embedded resource
    /// arrives in. The stream is read, not owned: the caller still disposes it.
    /// </summary>
    public static async Task<BitPdfSource> FromStreamAsync(Stream stream, string? fileName = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        // A seekable stream of known length is copied into a right-sized buffer; any
        // other one grows a MemoryStream, which is what a network stream needs.
        using var buffer = stream.CanSeek && stream.Length > 0
            ? new MemoryStream((int)Math.Min(Math.Max(stream.Length - stream.Position, 0), int.MaxValue))
            : new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);

        return FromBytes(buffer.ToArray(), fileName);
    }
}
