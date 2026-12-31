using Tavrn.Hosting.Security;
using Xunit;

namespace Tavrn.Hosting.Tests.Security;

public sealed class SecretBoxTests : IDisposable
{
    private const string Purpose = "example of account 1";

    private readonly Secret _key = Secret.CreateRandom(SecretBox.KeyBytes);

    public void Dispose()
    {
        _key.Dispose();
    }

    [Fact]
    public void TryOpen_WithTheSameKeyAndPurpose_ReturnsTheSecret()
    {
        byte[] sealedSecret = new SecretBox(_key).Seal("secret"u8, Purpose);

        Assert.True(new SecretBox(_key).TryOpen(sealedSecret, Purpose, out Secret? opened));

        Assert.Equal("secret"u8, opened.Bytes);
        opened.Dispose();
    }

    [Fact]
    public void TryOpen_WithAnotherKeyOrPurpose_IsRefused()
    {
        using Secret otherKey = Secret.CreateRandom(SecretBox.KeyBytes);
        byte[] sealedSecret = new SecretBox(_key).Seal("secret"u8, Purpose);

        Assert.False(new SecretBox(otherKey).TryOpen(sealedSecret, Purpose, out _));
        Assert.False(new SecretBox(_key).TryOpen(sealedSecret, "example of account 2", out _));
    }

    [Fact]
    public void TryOpen_AfterAnyByteWasChanged_IsRefused()
    {
        var box = new SecretBox(_key);
        byte[] sealedSecret = box.Seal("secret"u8, Purpose);

        for (int i = 0; i < sealedSecret.Length; i++)
        {
            byte[] changed = [.. sealedSecret];
            changed[i] ^= 1;
            Assert.False(box.TryOpen(changed, Purpose, out _));
        }

        Assert.False(box.TryOpen(sealedSecret.AsSpan(0, 10), Purpose, out _));
    }

    [Fact]
    public void Seal_OfTheSameSecret_IsDifferentEachTime()
    {
        var box = new SecretBox(_key);

        Assert.NotEqual(box.Seal("secret"u8, Purpose), box.Seal("secret"u8, Purpose));
    }
}
