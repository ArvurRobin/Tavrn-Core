using System.Security.Cryptography;
using Tavrn.Hosting.Security;
using Xunit;

namespace Tavrn.Hosting.Tests.Security;

public sealed class SigningKeyTests
{
    [Fact]
    public void TryImport_OfAnExportedKey_ReturnsTheSameKey()
    {
        using SigningKey original = SigningKey.Create();
        using Secret exported = original.Export();

        Assert.True(SigningKey.TryImport(exported.Bytes, out SigningKey? imported));

        Assert.Equal(original.PublicKey.ToArray(), imported.PublicKey.ToArray());
        imported.Dispose();
    }

    [Fact]
    public void Create_NeverRepeatsAKey()
    {
        using SigningKey first = SigningKey.Create();
        using SigningKey second = SigningKey.Create();

        Assert.NotEqual(first.PublicKey.ToArray(), second.PublicKey.ToArray());
    }

    [Fact]
    public void TryImport_OfAnotherCurve_IsRefused()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP384);

        Assert.False(SigningKey.TryImport(other.ExportPkcs8PrivateKey(), out _));
    }

    [Fact]
    public void TryImport_OfDamagedBytes_IsRefused()
    {
        using SigningKey key = SigningKey.Create();
        using Secret exported = key.Export();

        Assert.False(SigningKey.TryImport([], out _));
        Assert.False(SigningKey.TryImport("not a key"u8, out _));
        Assert.False(SigningKey.TryImport(exported.Bytes[..^1], out _));
        Assert.False(SigningKey.TryImport([.. exported.Bytes, 0], out _));
    }

    [Fact]
    public void ToString_HidesTheKey()
    {
        using SigningKey key = SigningKey.Create();

        Assert.Equal("hidden", $"{key}");
    }
}
