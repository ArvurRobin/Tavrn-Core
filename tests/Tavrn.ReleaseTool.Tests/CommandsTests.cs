using Tavrn.Hosting.Updates;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.ReleaseTool.Tests;

public sealed class CommandsTests : IDisposable
{
    private const string Password = "a long password for tests";

    private readonly TemporaryFolder _folder = new();
    private readonly StringWriter _output = new();
    private readonly StringWriter _errors = new();

    [Fact]
    public void Sign_WithACreatedKey_MakesAReleaseThatItsPublicHalfAccepts()
    {
        Assert.Equal(0, Run("create-key", KeyFile));
        byte[] publicKey = Convert.FromBase64String(_output.ToString().Trim().Split('\n')[^1]);
        WritePackage();

        Assert.Equal(0, Sign("1.2.3"));

        var trust = new ReleaseTrust("tavrn-node", [publicKey]);
        byte[] manifest = File.ReadAllBytes(_folder.File("release.json"));
        byte[] signature = File.ReadAllBytes(_folder.File("release.json.sig"));
        Assert.Equal(ReleaseProblem.None, trust.Check(manifest, signature, out Release? release));
        Assert.Equal(new Version(1, 2, 3), release!.Version);
        Assert.Equal("Tavrn.Node", release.Package.Start);
    }

    [Fact]
    public void CreateKey_OverAnExistingFile_IsRefused()
    {
        File.WriteAllText(KeyFile, "important");

        Assert.Equal(1, Run("create-key", KeyFile));

        Assert.Equal("important", File.ReadAllText(KeyFile));
    }

    [Fact]
    public void CreateKey_WithoutAnAcceptedPassword_WritesNothing()
    {
        Assert.Equal(1, Create(newPassword: null).Run(["create-key", KeyFile]));

        Assert.False(File.Exists(KeyFile));
    }

    [Fact]
    public void Sign_WithAWrongPassword_WritesNothing()
    {
        Run("create-key", KeyFile);
        WritePackage();

        Assert.Equal(1, Create(password: "another password").Run(SignArguments("1.2.3")));

        Assert.False(File.Exists(_folder.File("release.json")));
    }

    [Theory]
    [InlineData("1.2")]
    [InlineData("v1.2.3")]
    [InlineData("1.2.4")]
    public void Sign_WithoutAFittingVersionOrPackage_IsRefused(string version)
    {
        Run("create-key", KeyFile);
        WritePackage();

        Assert.Equal(1, Sign(version));
    }

    [Fact]
    public void Run_WithUnknownArguments_ShowsTheUsage()
    {
        Assert.Equal(1, Run("publish"));

        Assert.Contains("create-key", _errors.ToString(), StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _folder.Dispose();
        _output.Dispose();
        _errors.Dispose();
    }

    private string KeyFile => _folder.File("release.key");

    private void WritePackage()
    {
        TestPackage.Write(
            _folder.File($"tavrn-node-1.2.3-{ReleaseTrust.ThisSystem}.tar.gz"),
            ("tavrn-node/Tavrn.Node", "program"),
            ("tavrn-node/wwwroot/index.html", "page"));
    }

    private int Sign(string version)
    {
        return Run(SignArguments(version));
    }

    private string[] SignArguments(string version)
    {
        return ["sign", _folder.Path, "--program", "tavrn-node", "--version", version, "--key", KeyFile];
    }

    private int Run(params string[] arguments)
    {
        return Create().Run(arguments);
    }

    private Commands Create(string password = Password, string? newPassword = Password)
    {
        return new Commands(_output, _errors, new TestClock(), _ => password, _ => newPassword);
    }
}
