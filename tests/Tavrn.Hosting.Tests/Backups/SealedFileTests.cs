using System.Security.Cryptography;
using Tavrn.Hosting.Backups;
using Tavrn.Hosting.Security;
using Xunit;

namespace Tavrn.Hosting.Tests.Backups;

public sealed class SealedFileTests
{
    private const int SealedPieceBytes = SealedFile.PieceBytes + SealedFile.TagBytes;

    private readonly Secret _key = Secret.CreateRandom(32);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(SealedFile.PieceBytes - 1)]
    [InlineData(SealedFile.PieceBytes)]
    [InlineData(SealedFile.PieceBytes + 1)]
    [InlineData((3 * SealedFile.PieceBytes) + 5)]
    public void Read_OfAnySize_ReturnsWhatWasWritten(int length)
    {
        byte[] content = RandomNumberGenerator.GetBytes(length);

        Assert.Equal(content, Read(Seal(content)));
    }

    [Fact]
    public void Read_WithAPassword_ReturnsWhatWasWritten()
    {
        var file = new MemoryStream();
        using (var writer = SealedWriter.ForPassword(file, "a password for tests"))
        {
            writer.Write("content"u8);
            writer.Finish();
        }

        Assert.True(SealedReader.NeedsPassword(file));
        Assert.Null(SealedReader.TryOpen(file, [_key]));
        Assert.Null(SealedReader.TryOpen(file, "another password"));
        using SealedReader reader = SealedReader.TryOpen(file, "a password for tests")!;
        Assert.Equal("content"u8, ReadAll(reader));
    }

    [Fact]
    public void TryOpen_WithSeveralKeys_FindsTheRightOne()
    {
        using var other = Secret.CreateRandom(32);
        var file = new MemoryStream(Seal([1, 2, 3]));

        Assert.Null(SealedReader.TryOpen(file, [other]));
        using SealedReader reader = SealedReader.TryOpen(file, [other, _key])!;
        Assert.Equal([1, 2, 3], ReadAll(reader));
    }

    [Fact]
    public void Seal_NeverWritesReadableContentOrTheSameFileTwice()
    {
        byte[] content = new byte[1000];

        Assert.NotEqual(Seal(content), Seal(content));
        Assert.Equal(-1, Seal(content).AsSpan().IndexOf(new byte[16]));
    }

    [Theory]
    [InlineData(SealedFile.HeaderBytes - 1)]
    [InlineData(SealedFile.HeaderBytes + 5)]
    [InlineData(SealedFile.HeaderBytes + SealedPieceBytes + 5)]
    [InlineData(SealedFile.HeaderBytes + (2 * SealedPieceBytes) + 5)]
    public void Read_OfAChangedFile_IsRefused(int position)
    {
        byte[] file = SealThreePieces();
        file[position] ^= 1;

        AssertRefused(file);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Read_OfAFileCutOffBetweenPieces_IsRefused(int pieces)
    {
        AssertRefused(SealThreePieces()[..(SealedFile.HeaderBytes + (pieces * SealedPieceBytes))]);
    }

    [Fact]
    public void Read_OfSwappedPieces_IsRefused()
    {
        byte[] file = SealThreePieces();
        byte[] first = file[SealedFile.HeaderBytes..(SealedFile.HeaderBytes + SealedPieceBytes)];
        Span<byte> second = file.AsSpan(SealedFile.HeaderBytes + SealedPieceBytes, SealedPieceBytes);
        second.CopyTo(file.AsSpan(SealedFile.HeaderBytes));
        first.CopyTo(second);

        AssertRefused(file);
    }

    [Fact]
    public void Read_OfAFileThatWasNeverFinished_IsRefused()
    {
        var file = new MemoryStream();
        using (var writer = SealedWriter.ForKey(file, _key))
        {
            writer.Write(new byte[2 * SealedFile.PieceBytes]);
        }

        AssertRefused(file.ToArray());
    }

    [Fact]
    public void TryOpen_OfSomethingElse_ReturnsNothing()
    {
        Assert.Null(SealedReader.TryOpen(new MemoryStream(), [_key]));
        Assert.Null(SealedReader.TryOpen(new MemoryStream(new byte[1000]), [_key]));
    }

    private byte[] SealThreePieces()
    {
        return Seal(RandomNumberGenerator.GetBytes((2 * SealedFile.PieceBytes) + 100));
    }

    private byte[] Seal(byte[] content)
    {
        var file = new MemoryStream();
        using var writer = SealedWriter.ForKey(file, _key);
        writer.Write(content);
        writer.Finish();
        return file.ToArray();
    }

    private byte[] Read(byte[] file)
    {
        using SealedReader reader = SealedReader.TryOpen(new MemoryStream(file), [_key])!;
        return ReadAll(reader);
    }

    /// <summary>A damaged first piece looks like a wrong key, a later one is noticed while reading.</summary>
    private void AssertRefused(byte[] file)
    {
        using SealedReader? reader = SealedReader.TryOpen(new MemoryStream(file), [_key]);
        if (reader is not null)
        {
            Assert.Throws<InvalidDataException>(() => ReadAll(reader));
        }
    }

    private static byte[] ReadAll(Stream stream)
    {
        var content = new MemoryStream();
        stream.CopyTo(content);
        return content.ToArray();
    }
}
