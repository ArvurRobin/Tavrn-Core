namespace Tavrn.Hosting.Backups;

/// <summary>Lets a long copy be stopped, because neither archives nor hashes can be cancelled themselves.</summary>
internal sealed class CancellableStream : Stream
{
    private readonly Stream _source;
    private readonly CancellationToken _cancellationToken;

    /// <param name="source">Is closed together with this.</param>
    /// <param name="cancellationToken">Lets the next read fail.</param>
    public CancellableStream(Stream source, CancellationToken cancellationToken)
    {
        _source = source;
        _cancellationToken = cancellationToken;
    }

    public override bool CanRead => true;

    public override bool CanSeek => _source.CanSeek;

    public override bool CanWrite => false;

    public override long Length => _source.Length;

    public override long Position
    {
        get => _source.Position;
        set => _source.Position = value;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        return _source.Read(buffer);
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        return _source.Seek(offset, origin);
    }

    public override void Flush()
    {
        // Nothing is ever written.
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _source.Dispose();
        }

        base.Dispose(disposing);
    }
}
