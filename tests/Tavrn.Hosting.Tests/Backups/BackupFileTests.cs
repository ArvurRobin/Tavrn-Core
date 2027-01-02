using System.Text;
using Tavrn.Hosting.Backups;
using Tavrn.Hosting.Security;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Backups;

public sealed class BackupFileTests : IDisposable
{
    private static readonly BackupManifest s_manifest =
        new(BackupManifest.CurrentFormat, "tavrn-node", "id", "1.0.0", 16, new TestClock().Now, 7);

    private static readonly Pace s_fast = Pace.WithoutRest(CancellationToken.None);

    private readonly TemporaryFolder _folder = new();
    private readonly Secret _key = Secret.CreateRandom(32);

    [Fact]
    public void ExtractTo_ReturnsEveryPart()
    {
        WriteBackup(Part("a.key", "secret"), Part("tavrn.db", new string('x', 500_000)));
        string target = Directory.CreateDirectory(_folder.File("target")).FullName;

        using FileStream file = File.OpenRead(BackupPath);
        using BackupReader reader = BackupReader.TryOpen(file, [_key])!;
        reader.ExtractTo(name => name is "a.key" or "tavrn.db" ? Path.Combine(target, name) : null);

        Assert.Equal(s_manifest, reader.Manifest);
        Assert.Equal("secret", File.ReadAllText(Path.Combine(target, "a.key")));
        Assert.Equal(new string('x', 500_000), File.ReadAllText(Path.Combine(target, "tavrn.db")));
    }

    [Fact]
    public void Write_CompressesAndLeavesNothingElse()
    {
        WriteBackup(Part("tavrn.db", new string('x', 500_000)));

        Assert.Equal([BackupPath], Directory.GetFiles(_folder.Path));
        Assert.InRange(new FileInfo(BackupPath).Length, 1, 10_000);
    }

    [Fact]
    public void ExtractTo_WithAnUnknownPart_IsRefused()
    {
        WriteBackup(Part("../outside", "x"));
        using FileStream file = File.OpenRead(BackupPath);
        using BackupReader reader = BackupReader.TryOpen(file, [_key])!;

        Assert.Throws<InvalidDataException>(() => reader.ExtractTo(
            name => name == "tavrn.db" ? _folder.File(name) : null));
    }

    [Fact]
    public void Write_OfContentThatChangesMeanwhile_IsNoticedAndLeavesNothing()
    {
        int opened = 0;
        var changing = new BackupPart("tavrn.db", () => new MemoryStream([(byte)opened++]));

        Assert.Throws<InvalidDataException>(() => WriteBackup(changing));

        Assert.Empty(Directory.GetFiles(_folder.Path));
    }

    [Fact]
    public void Write_WhenCancelled_LeavesNothing()
    {
        Assert.Throws<OperationCanceledException>(() => BackupFile.Write(
            BackupPath,
            s_manifest,
            [Part("tavrn.db", "x")],
            _key,
            Pace.WithoutRest(new CancellationToken(canceled: true))));

        Assert.Empty(Directory.GetFiles(_folder.Path));
    }

    [Fact]
    public void TryOpen_OfANewerFormat_IsRefused()
    {
        BackupManifest newer = s_manifest with { FormatVersion = BackupManifest.CurrentFormat + 1 };

        // Writing reads the file back, so it is refused there already.
        Assert.Throws<InvalidDataException>(
            () => BackupFile.Write(BackupPath, newer, [], _key, s_fast));
    }

    [Fact]
    public void TryOpen_WithThePasswordOfAMove_Works()
    {
        BackupFile.Write(BackupPath, s_manifest, [Part("a", "x")], "password for tests", s_fast);
        using FileStream file = File.OpenRead(BackupPath);

        Assert.True(BackupReader.NeedsPassword(file));
        Assert.Null(BackupReader.TryOpen(file, "wrong"));
        using BackupReader? reader = BackupReader.TryOpen(file, "password for tests");
        Assert.NotNull(reader);
    }

    public void Dispose()
    {
        _key.Dispose();
        _folder.Dispose();
    }

    private string BackupPath => _folder.File("test.tavrn-backup");

    private static BackupPart Part(string name, string content)
    {
        return BackupPart.FromBytes(name, Encoding.UTF8.GetBytes(content));
    }

    private void WriteBackup(params BackupPart[] parts)
    {
        BackupFile.Write(BackupPath, s_manifest, parts, _key, s_fast);
    }
}
