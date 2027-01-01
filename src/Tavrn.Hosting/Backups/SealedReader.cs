using System.Security.Cryptography;
using Tavrn.Hosting.Security;

namespace Tavrn.Hosting.Backups;

/// <summary>Decrypts what <see cref="SealedWriter"/> has written, and hands out nothing that was changed.</summary>
internal sealed class SealedReader : Stream
{
    private readonly Stream _source;
    private readonly Secret _fileKey;
    private readonly AesGcm _aes;
    private readonly byte[] _piece = new byte[SealedFile.PieceBytes];

    // One piece and one byte of the next one, which tells whether this is the last.
    private readonly byte[] _sealed = new byte[SealedFile.PieceBytes + SealedFile.TagBytes + 1];
    private int _sealedLength;
    private int _pieceLength;
    private int _position;
    private uint _pieceNumber;
    private bool _isAtEnd;

    private SealedReader(Stream source, Secret fileKey)
    {
        _source = source;
        _fileKey = fileKey;
        _aes = new AesGcm(fileKey.Bytes, SealedFile.TagBytes);
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Opens a file with one of these keys.</summary>
    /// <param name="source">Stays open, and must be able to go back.</param>
    /// <param name="keys">All keys that may fit.</param>
    /// <returns>Nothing if no key fits, or if the file is something else.</returns>
    public static SealedReader? TryOpen(Stream source, IEnumerable<Secret> keys)
    {
        byte[]? header = ReadHeader(source, SealedKeyKind.StoredKey);
        return header is null
            ? null
            : keys
                .Select(key => TryKey(source, SealedFile.DeriveKey(key, header)))
                .FirstOrDefault(reader => reader is not null);
    }

    /// <inheritdoc cref="TryOpen(Stream, IEnumerable{Secret})" />
    public static SealedReader? TryOpen(Stream source, string password)
    {
        byte[]? header = ReadHeader(source, SealedKeyKind.Password);
        return header is null ? null : TryKey(source, SealedFile.DeriveKey(password, header));
    }

    /// <summary>Tells whether a password opens the file, and not a stored key.</summary>
    public static bool NeedsPassword(Stream source)
    {
        return ReadHeader(source, SealedKeyKind.Password) is not null;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <exception cref="InvalidDataException">The file is damaged, was changed, or its end is missing.</exception>
    public override int Read(Span<byte> buffer)
    {
        if (_position == _pieceLength)
        {
            if (_isAtEnd || buffer.IsEmpty)
            {
                return 0;
            }

            if (!TryOpenPiece())
            {
                throw new InvalidDataException("The file is damaged or incomplete.");
            }
        }

        int length = Math.Min(buffer.Length, _pieceLength - _position);
        _piece.AsSpan(_position, length).CopyTo(buffer);
        _position += length;
        return length;
    }

    public override void Flush()
    {
        // Nothing is ever written.
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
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
            _aes.Dispose();
            _fileKey.Dispose();
            CryptographicOperations.ZeroMemory(_piece);
        }

        base.Dispose(disposing);
    }

    private static byte[]? ReadHeader(Stream source, SealedKeyKind kind)
    {
        byte[] header = new byte[SealedFile.HeaderBytes];
        source.Position = 0;
        int length = source.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        return length == header.Length && SealedFile.ReadKind(header) == kind ? header : null;
    }

    /// <summary>Only the right key opens the first piece.</summary>
    private static SealedReader? TryKey(Stream source, Secret fileKey)
    {
        source.Position = SealedFile.HeaderBytes;
        var reader = new SealedReader(source, fileKey);
        if (reader.TryOpenPiece())
        {
            return reader;
        }

        reader.Dispose();
        return null;
    }

    private bool TryOpenPiece()
    {
        _sealedLength += _source.ReadAtLeast(
            _sealed.AsSpan(_sealedLength),
            _sealed.Length - _sealedLength,
            throwOnEndOfStream: false);
        bool isLast = _sealedLength < _sealed.Length;
        int length = (isLast ? _sealedLength : _sealed.Length - 1) - SealedFile.TagBytes;
        if (length < 0)
        {
            return false;
        }

        Span<byte> nonce = stackalloc byte[SealedFile.NonceBytes];
        SealedFile.WriteNonce(nonce, _pieceNumber, isLast);
        try
        {
            _aes.Decrypt(
                nonce,
                _sealed.AsSpan(0, length),
                _sealed.AsSpan(length, SealedFile.TagBytes),
                _piece.AsSpan(0, length));
        }
        catch (AuthenticationTagMismatchException)
        {
            return false;
        }

        // Keeps the one byte that already belongs to the next piece.
        _sealed[0] = _sealed[^1];
        _sealedLength = isLast ? 0 : 1;
        _pieceNumber = checked(_pieceNumber + 1);
        _pieceLength = length;
        _position = 0;
        _isAtEnd = isLast;
        return true;
    }
}
