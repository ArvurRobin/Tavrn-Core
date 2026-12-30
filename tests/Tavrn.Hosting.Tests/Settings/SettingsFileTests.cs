using Tavrn.Hosting.Settings;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Settings;

public sealed class SettingsFileTests : IDisposable
{
    private readonly TemporaryFolder _temporary = new();

    public void Dispose()
    {
        _temporary.Dispose();
    }

    [Fact]
    public void TryLoadOrCreate_WithoutFile_WritesTheDefaultValues()
    {
        bool isLoaded = Load(out ExampleSettings? settings, out string? problem);

        Assert.True(isLoaded);
        Assert.Null(problem);
        Assert.Equal(8080, settings?.Port);
        Assert.Contains("\"port\": 8080", File.ReadAllText(Path), StringComparison.Ordinal);
        Assert.Single(Directory.GetFiles(_temporary.Path));
    }

    [Fact]
    public void TryLoadOrCreate_WithFile_ReadsItAndAllowsComments()
    {
        File.WriteAllText(Path, """
            {
              // The port for apps and browsers.
              "port": 9000
            }
            """);

        bool isLoaded = Load(out ExampleSettings? settings, out _);

        Assert.True(isLoaded);
        Assert.Equal(9000, settings?.Port);
    }

    [Theory]
    [InlineData("""{ "port": "many" }""")]
    [InlineData("""{ "prot": 9000 }""")]
    [InlineData("""{ "port": 9000""")]
    [InlineData("null")]
    [InlineData("")]
    public void TryLoadOrCreate_WithUnusableFile_IsRefusedWithAReason(string content)
    {
        File.WriteAllText(Path, content);

        bool isLoaded = Load(out ExampleSettings? settings, out string? problem);

        Assert.False(isLoaded);
        Assert.Null(settings);
        Assert.False(string.IsNullOrEmpty(problem));
        Assert.Equal(content, File.ReadAllText(Path));
    }

    [Fact]
    public void TryLoadOrCreate_WithHugeFile_IsRefused()
    {
        File.WriteAllText(Path, new string(' ', 100_000));

        Assert.False(Load(out _, out _));
    }

    [Fact]
    public void TryLoadOrCreate_WhereAFolderIsInTheWay_IsRefusedWithAReason()
    {
        Directory.CreateDirectory(Path);

        Assert.False(Load(out ExampleSettings? settings, out string? problem));
        Assert.Null(settings);
        Assert.False(string.IsNullOrEmpty(problem));
    }

    private string Path => _temporary.File("settings.json");

    private bool Load(out ExampleSettings? settings, out string? problem)
    {
        return SettingsFile.TryLoadOrCreate(
            Path,
            ExampleSettingsFormat.Default.ExampleSettings,
            out settings,
            out problem);
    }
}
