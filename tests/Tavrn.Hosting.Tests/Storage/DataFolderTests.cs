using Tavrn.Hosting.Storage;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Storage;

public sealed class DataFolderTests : IDisposable
{
    private readonly TemporaryFolder _temporary = new();

    public void Dispose()
    {
        _temporary.Dispose();
    }

    [Fact]
    public void Open_WhenMissing_CreatesFolderAndLogFolder()
    {
        string path = _temporary.File("data");

        DataFolder folder = DataFolder.Open(path);

        Assert.Equal(path, folder.Path);
        Assert.True(Directory.Exists(folder.LogFolder));
        Assert.StartsWith(path, folder.SettingsFile, StringComparison.Ordinal);
    }

    [Fact]
    public void Open_OnLinux_GivesOtherAccountsNoAccess()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows sets access rights when the program is installed.");
            return;
        }

        DataFolder folder = DataFolder.Open(_temporary.File("data"));

        UnixFileMode ownerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        Assert.Equal(ownerOnly, File.GetUnixFileMode(folder.Path));
        Assert.Equal(ownerOnly, File.GetUnixFileMode(folder.LogFolder));
    }

    [Fact]
    public void Open_WhenFolderExists_KeepsItsContent()
    {
        DataFolder first = DataFolder.Open(_temporary.File("data"));
        File.WriteAllText(first.SettingsFile, "{}");

        DataFolder second = DataFolder.Open(first.Path);

        Assert.True(File.Exists(second.SettingsFile));
    }

    [Fact]
    public void Open_WhereAFileIsInTheWay_Fails()
    {
        string path = _temporary.File("data");
        File.WriteAllText(path, "");

        Assert.Throws<IOException>(() => DataFolder.Open(path));
    }

    [Fact]
    public void DefaultPath_ContainsTheProgramName()
    {
        Assert.EndsWith("tavrn-server", DataFolder.DefaultPath("tavrn-server"), StringComparison.Ordinal);
    }
}
