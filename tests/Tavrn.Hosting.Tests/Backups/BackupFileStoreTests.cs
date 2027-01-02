using System.Security.Cryptography;
using System.Text;
using Tavrn.Hosting.Backups;
using Tavrn.Hosting.Security;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Backups;

public sealed class BackupFileStoreTests : IDisposable
{
    private static readonly DateTimeOffset s_start = new TestClock().Now;
    private static readonly Pace s_fast = Pace.WithoutRest(CancellationToken.None);

    private readonly TemporaryFolder _folder = new();
    private readonly Secret _key = Secret.CreateRandom(32);

    [Fact]
    public void TryRestore_ReturnsWhatWasAdded()
    {
        byte[] hash = Add(Open(), "a picture");

        Assert.Equal("a picture", Restore(hash));
    }

    [Fact]
    public void StoredFiles_RevealNeitherTheirContentNorTheirHash()
    {
        byte[] hash = Add(Open(), "a picture");

        string stored = Assert.Single(ListStored());
        Assert.DoesNotContain("a picture", File.ReadAllText(stored), StringComparison.Ordinal);
        Assert.DoesNotContain(Convert.ToHexStringLower(hash)[..8], stored, StringComparison.Ordinal);
    }

    [Fact]
    public void Keep_OnlyKnowsFilesThatAreThere()
    {
        byte[] hash = Add(Open(), "a picture");

        Assert.True(Open().Keep(hash));
        Assert.False(Open().Keep(SHA256.HashData("another one"u8)));
    }

    [Fact]
    public void CleanUp_DeletesAFileOnceNoBackupNeedsIt()
    {
        byte[] hash = Add(Open(), "a picture");

        // The second backup does not contain it any more, but the first one is still there.
        Open().CleanUp(s_start.AddDays(1), oldest: s_start);
        Assert.Equal("a picture", Restore(hash));

        Open().CleanUp(s_start.AddDays(2), oldest: s_start.AddDays(1));
        Assert.Equal("a picture", Restore(hash));

        Open().CleanUp(s_start.AddDays(3), oldest: s_start.AddDays(2));
        Assert.Null(Restore(hash));
        Assert.Empty(ListStored());
    }

    [Fact]
    public void Keep_OfAFileThatWasNotNeededForAWhile_SavesIt()
    {
        byte[] hash = Add(Open(), "a picture");
        Open().CleanUp(s_start.AddDays(1), oldest: s_start);

        BackupFileStore store = Open();
        Assert.True(store.Keep(hash));
        store.CleanUp(s_start.AddDays(9), oldest: s_start.AddDays(8));

        Assert.Equal("a picture", Restore(hash));
    }

    [Fact]
    public void TryAdd_OfContentThatIsDamagedOrMissing_AddsNothing()
    {
        BackupFileStore store = Open();
        string path = Write("a picture");

        Assert.False(store.TryAdd(SHA256.HashData("something else"u8), path, s_fast));
        Assert.False(store.TryAdd(SHA256.HashData("something else"u8), _folder.File("missing"), s_fast));

        Assert.Empty(ListStored());
    }

    [Fact]
    public void TryRestore_OfADamagedFile_Fails()
    {
        byte[] hash = Add(Open(), "a picture");
        string stored = Assert.Single(ListStored());
        byte[] content = File.ReadAllBytes(stored);
        content[^1] ^= 1;
        File.WriteAllBytes(stored, content);

        Assert.Null(Restore(hash));
    }

    [Fact]
    public void TryRestore_WithAnotherKey_FindsNothing()
    {
        byte[] hash = Add(Open(), "a picture");
        using Secret other = Secret.CreateRandom(32);

        Assert.False(new BackupFileStore(_folder.Path, "test", [other])
            .TryRestore(hash, _folder.File("restored"), s_fast));
    }

    public void Dispose()
    {
        _key.Dispose();
        _folder.Dispose();
    }

    private BackupFileStore Open()
    {
        return new BackupFileStore(_folder.Path, "test", [_key]);
    }

    private string Write(string text)
    {
        string path = _folder.File("upload");
        File.WriteAllText(path, text);
        return path;
    }

    private byte[] Add(BackupFileStore store, string text)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        Assert.False(store.Keep(hash));
        Assert.True(store.TryAdd(hash, Write(text), s_fast));
        return hash;
    }

    private string? Restore(byte[] hash)
    {
        string target = _folder.File("restored");
        File.Delete(target);
        return Open().TryRestore(hash, target, s_fast) ? File.ReadAllText(target) : null;
    }

    private string[] ListStored()
    {
        string folder = _folder.File("test-files");
        return Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories) : [];
    }
}
