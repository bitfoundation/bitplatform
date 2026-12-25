namespace Bit.BlazorUI;

// The content of a file a BitFileManager uploads through its provider (BL-56 §8), read off the browser: it counts what the
// provider reads of it, which is the upload's progress whether or not the provider reports any of its own. Read-only and
// forward-only, as the stream it reads is; disposing it disposes that one.
internal sealed class _BitFileManagerReadStream : Stream
{
    private readonly Stream _inner;
    private readonly IProgress<long> _progress;
    private long _read;

    public _BitFileManagerReadStream(Stream inner, IProgress<long> progress)
    {
        _inner = inner;
        _progress = progress;
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => _inner.Length;

    public override long Position
    {
        get => _read;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Count(_inner.Read(buffer, offset, count));

    public override int Read(Span<byte> buffer) => Count(_inner.Read(buffer));

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        Count(await _inner.ReadAsync(buffer.AsMemory(offset, count), cancellationToken));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        Count(await _inner.ReadAsync(buffer, cancellationToken));

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing) _inner.Dispose();

        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await _inner.DisposeAsync();

        await base.DisposeAsync();
    }

    private int Count(int read)
    {
        if (read > 0)
        {
            _read += read;
            _progress.Report(_read);
        }

        return read;
    }
}
