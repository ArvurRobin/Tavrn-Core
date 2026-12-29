using Xunit;

namespace Tavrn.LoadGenerator.Tests;

public sealed class LoadOptionsTests
{
    [Fact]
    public void Parse_WithAllArguments_ReadsThem()
    {
        LoadOptions? options = LoadOptions.Parse(["ws://127.0.0.1:8080/connect", "200", "10", "30", "4711"]);

        Assert.Equal(
            new LoadOptions(new Uri("ws://127.0.0.1:8080/connect"), 200, 10, TimeSpan.FromSeconds(30), 4711),
            options);
    }

    [Theory]
    [InlineData("ws://127.0.0.1", "200", "10")]
    [InlineData("http://127.0.0.1", "200", "10", "30")]
    [InlineData("not an address", "200", "10", "30")]
    [InlineData("ws://127.0.0.1", "0", "10", "30")]
    [InlineData("ws://127.0.0.1", "200", "-1", "30")]
    [InlineData("ws://127.0.0.1", "200", "10", "soon")]
    [InlineData("ws://127.0.0.1", "200", "10", "30", "none")]
    public void Parse_WithSenselessArguments_IsRefused(params string[] arguments)
    {
        Assert.Null(LoadOptions.Parse(arguments));
    }
}
