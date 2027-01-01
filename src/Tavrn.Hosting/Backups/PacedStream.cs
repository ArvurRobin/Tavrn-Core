namespace Tavrn.Hosting.Backups;

/// <summary>Slows down whoever reads it, because neither archives nor hashes can rest by themselves.</summary>
internal sealed class PacedStream : Stream
{
    private readonly Stream _source;
    private readonly Pace _pace;

    /// <param name="source">Is closed together with this.</param>
    /// <param name="pace">Rests before each read.</param>
    public PacedStream(Stream source, Pace pace)
    {
        _source = source;
        _pace = pace;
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
        _pace.Continue();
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
