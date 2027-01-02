using System.Buffers;
using System.Net;

namespace Tavrn.Client;

/// <summary>Sends a file from some byte on, in small pieces, so that it never lies in the memory as a whole.</summary>
internal sealed class FilePart : HttpContent
{
    private const int PieceBytes = 64 * 1024;

    private readonly Stream _source;
    private readonly long _offset;

    /// <param name="source">Stays open, so that the rest can be sent later. It must be able to go back.</param>
    /// <param name="offset">The first byte to send.</param>
    public FilePart(Stream source, long offset)
    {
        _source = source;
        _offset = offset;
    }

    protected override bool TryComputeLength(out long length)
    {
        length = _source.Length - _offset;
        return true;
    }

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        return SerializeToStreamAsync(stream, context, CancellationToken.None);
    }

    protected override async Task SerializeToStreamAsync(
        Stream stream,
        TransportContext? context,
        CancellationToken cancellationToken)
    {
        _source.Position = _offset;
        byte[] piece = ArrayPool<byte>.Shared.Rent(PieceBytes);
        try
        {
            int length;
            while ((length = await _source.ReadAsync(piece, cancellationToken)) > 0)
            {
                await stream.WriteAsync(piece.AsMemory(0, length), cancellationToken);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(piece);
        }
    }
}
