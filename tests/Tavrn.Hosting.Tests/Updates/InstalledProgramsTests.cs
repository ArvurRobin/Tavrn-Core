using Tavrn.Hosting.Updates;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Updates;

public sealed class InstalledProgramsTests : IDisposable
{
    private static readonly Version s_version = new(1, 2, 3);

    private readonly TestReleases _releases = new();
    private readonly TemporaryFolder _folder = new();
    private readonly InstalledPrograms _programs;

    public InstalledProgramsTests()
    {
        _programs = new InstalledPrograms(_folder.File("program"), _releases.Trust);
    }

    [Fact]
    public void Install_OfARelease_MakesItStartable()
    {
        Install();

        string start = _programs.FindStart(s_version)!;
        Assert.Equal("program 1.2.3", File.ReadAllText(start));
        Assert.True(OperatingSystem.IsWindows() || File.GetUnixFileMode(start).HasFlag(UnixFileMode.UserExecute));
        Assert.Null(_programs.FindStart(new Version(1, 2, 4)));
    }

    [Theory]
    [InlineData("tavrn-node/../../outside")]
    [InlineData("tavrn-node//etc/outside")]
    [InlineData("tavrn-node/extra")]
    [InlineData("tavrn-node/Tavrn.Node")]
    public void Install_WithAFileTooMany_IsRefusedAndLeavesNothing(string extra)
    {
        Release release = _releases.Publish("1.2.3");
        TestPackage.Write(
            _releases.PackageFile("1.2.3"),
            ("tavrn-node/Tavrn.Node", "program 1.2.3"),
            ("tavrn-node/wwwroot/index.html", "page"),
            (extra, "x"));

        AssertRefused(release);
    }

    [Theory]
    [InlineData("program 1.2.4")]
    [InlineData("program")]
    public void Install_WithAChangedFile_IsRefusedAndLeavesNothing(string content)
    {
        Release release = _releases.Publish("1.2.3");
        TestPackage.Write(
            _releases.PackageFile("1.2.3"),
            ("tavrn-node/Tavrn.Node", content),
            ("tavrn-node/wwwroot/index.html", "page"));

        AssertRefused(release);
    }

    [Fact]
    public void Install_WithAMissingFile_IsRefusedAndLeavesNothing()
    {
        Release release = _releases.Publish("1.2.3");
        TestPackage.Write(_releases.PackageFile("1.2.3"), ("tavrn-node/Tavrn.Node", "program 1.2.3"));

        AssertRefused(release);
    }

    [Fact]
    public void FindStart_AfterAFileWasChangedOrAdded_ReturnsNothing()
    {
        Install();
        string files = Path.GetDirectoryName(_programs.FindStart(s_version)!)!;

        File.WriteAllText(Path.Combine(files, "extra.so"), "x");
        Assert.Null(_programs.FindStart(s_version));

        File.Delete(Path.Combine(files, "extra.so"));
        Assert.NotNull(_programs.FindStart(s_version));

        File.WriteAllText(Path.Combine(files, "wwwroot", "index.html"), "gape");
        Assert.Null(_programs.FindStart(s_version));
    }

    [Fact]
    public void RemoveOthers_KeepsOnlyOne()
    {
        Install();
        Directory.CreateDirectory(_folder.File("program/1.0.0/files"));

        _programs.RemoveOthers(s_version);
        Assert.NotNull(_programs.FindStart(s_version));
        Assert.False(Directory.Exists(_folder.File("program/1.0.0")));

        _programs.RemoveOthers(keep: null);
        Assert.Null(_programs.FindStart(s_version));
    }

    public void Dispose()
    {
        _releases.Dispose();
        _folder.Dispose();
    }

    private void Install()
    {
        _programs.Install(_releases.Publish("1.2.3"), _releases.PackageFile("1.2.3"));
    }

    private void AssertRefused(Release release)
    {
        Assert.Throws<InvalidDataException>(() => _programs.Install(release, _releases.PackageFile("1.2.3")));
        Assert.Empty(Directory.GetDirectories(_folder.File("program")));
    }
}
