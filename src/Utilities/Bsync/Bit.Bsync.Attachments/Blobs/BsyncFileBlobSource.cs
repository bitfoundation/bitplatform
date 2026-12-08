namespace Bit.Bsync;

/// <summary>A file on disk.</summary>
public sealed class BsyncFileBlobSource : IBsyncBlobSource
{
    private readonly string _path;

    /// <summary>Creates the source.</summary>
    public BsyncFileBlobSource(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _path = path;
        Length = new FileInfo(path).Length;
    }

    /// <inheritdoc />
    public long Length { get; }

    /// <inheritdoc />
    public ValueTask<Stream> OpenAsync(long offset, CancellationToken cancellationToken = default)
    {
        var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        stream.Position = offset;
        return ValueTask.FromResult<Stream>(stream);
    }
}
