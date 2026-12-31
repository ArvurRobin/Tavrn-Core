using Tavrn.Hosting.Security;
using Xunit;

namespace Tavrn.Hosting.Tests.Security;

public sealed class SecretTests
{
    [Fact]
    public void ToString_HidesTheSecret()
    {
        using var secret = new Secret([1, 2, 3]);

        Assert.Equal("hidden", $"{secret}");
    }

    [Fact]
    public void Dispose_WipesTheBytes()
    {
        byte[] bytes = [1, 2, 3];
        var secret = new Secret(bytes);

        secret.Dispose();

        Assert.Equal([0, 0, 0], bytes);
    }

    [Fact]
    public void CreateRandom_NeverRepeatsASecret()
    {
        using Secret first = Secret.CreateRandom(32);
        using Secret second = Secret.CreateRandom(32);

        Assert.Equal(32, first.Bytes.Length);
        Assert.NotEqual(first.Bytes.ToArray(), second.Bytes.ToArray());
    }
}
