using Tavrn.Hosting.Storage;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Storage;

public sealed class DurableFileTests : IDisposable
{
    private readonly TemporaryFolder _temporary = new();

    private string FilePath => _temporary.File("example");

    public void Dispose()
    {
        _temporary.Dispose();
    }

    [Fact]
    public void Create_WritesTheContentAndLeavesNoOtherFile()
    {
        DurableFile.Create(FilePath, "content"u8);

        Assert.Equal("content", File.ReadAllText(FilePath));
        Assert.Equal([FilePath], Directory.GetFiles(_temporary.Path));
    }

    [Fact]
    public void Create_WhenTheFileExists_FailsAndKeepsIt()
    {
        DurableFile.Create(FilePath, "first"u8);

        Assert.Throws<IOException>(() => DurableFile.Create(FilePath, "second"u8));

        Assert.Equal("first", File.ReadAllText(FilePath));
    }

    [Fact]
    public void Replace_WhenTheFileExists_LeavesOnlyTheNewContent()
    {
        DurableFile.Replace(FilePath, "a longer first content"u8);

        DurableFile.Replace(FilePath, "second"u8);

        Assert.Equal("second", File.ReadAllText(FilePath));
    }

    [Fact]
    public void Create_AfterAPowerCutLeftAnUnfinishedFile_Works()
    {
        File.WriteAllText(FilePath + ".new", "only half of the cont");

        DurableFile.Create(FilePath, "content"u8);

        Assert.Equal("content", File.ReadAllText(FilePath));
    }

    [Fact]
    public void Create_OnLinux_GivesOtherAccountsNoAccess()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows sets access rights when the program is installed.");
            return;
        }

        DurableFile.Create(FilePath, "content"u8);

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(FilePath));
    }
}
