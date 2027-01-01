using System.Security.Cryptography;
using Tavrn.Hosting.Security;

namespace Tavrn.Hosting.Backups;

/// <summary>Encrypts everything that is written to it, see <see cref="SealedFile"/>.</summary>
internal sealed class SealedWriter : Stream
{
    private readonly Stream _target;
    private readonly Secret _fileKey;
    private readonly AesGcm _aes;
    private readonly byte[] _piece = new byte[SealedFile.PieceBytes];
    private readonly byte[] _sealed = new byte[SealedFile.PieceBytes + SealedFile.TagBytes];
    private int _filled;
    private uint _pieceNumber;

    private SealedWriter(Stream target, byte[] header, Secret fileKey)
    {
        _target = target;
        _fileKey = fileKey;
        _aes = new AesGcm(fileKey.Bytes, SealedFile.TagBytes);
        target.Write(header);
    }

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <param name="target">Stays open.</param>
    /// <param name="key">Opens the file again.</param>
    public static SealedWriter ForKey(Stream target, Secret key)
    {
        byte[] header = SealedFile.CreateHeader(SealedKeyKind.StoredKey);
        return new SealedWriter(target, header, SealedFile.DeriveKey(key, header));
    }

    /// <param name="target">Stays open.</param>
    /// <param name="password">Opens the file again.</param>
    public static SealedWriter ForPassword(Stream target, string password)
    {
        byte[] header = SealedFile.CreateHeader(SealedKeyKind.Password);
        return new SealedWriter(target, header, SealedFile.DeriveKey(password, header));
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        Write(buffer.AsSpan(offset, count));
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        while (!buffer.IsEmpty)
        {
            // Only once more follows, because the last piece is sealed differently.
            if (_filled == _piece.Length)
            {
                SealPiece(isLast: false);
            }

            int length = Math.Min(buffer.Length, _piece.Length - _filled);
            buffer[..length].CopyTo(_piece.AsSpan(_filled));
            _filled += length;
            buffer = buffer[length..];
        }
    }

    /// <summary>
    /// Writes the last piece. Without it, the file counts as cut off, so an aborted backup can never look complete.
    /// </summary>
    public void Finish()
    {
        SealPiece(isLast: true);
    }

    public override void Flush()
    {
        // Pieces are only written when they are full.
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _aes.Dispose();
            _fileKey.Dispose();
            CryptographicOperations.ZeroMemory(_piece);
        }

        base.Dispose(disposing);
    }

    private void SealPiece(bool isLast)
    {
        Span<byte> nonce = stackalloc byte[SealedFile.NonceBytes];
        SealedFile.WriteNonce(nonce, _pieceNumber, isLast);
        Span<byte> content = _sealed.AsSpan(0, _filled);
        _aes.Encrypt(nonce, _piece.AsSpan(0, _filled), content, _sealed.AsSpan(_filled, SealedFile.TagBytes));
        _target.Write(_sealed, 0, _filled + SealedFile.TagBytes);

        // 2^32 pieces are 256 TB, so this never starts again at 0.
        _pieceNumber = checked(_pieceNumber + 1);
        _filled = 0;
    }
}
