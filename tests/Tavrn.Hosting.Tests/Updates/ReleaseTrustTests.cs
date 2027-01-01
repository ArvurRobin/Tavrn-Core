using Tavrn.Hosting.Updates;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Updates;

public sealed class ReleaseTrustTests : IDisposable
{
    private readonly TestReleases _releases = new();

    [Fact]
    public void Check_OfASignedRelease_ReturnsIt()
    {
        _releases.Publish("1.2.3");

        Assert.Equal(
            ReleaseProblem.None,
            _releases.Trust.Check(_releases.Manifest, _releases.Signature, out Release? release));
        Assert.Equal(new Version(1, 2, 3), release!.Version);
        Assert.Equal(["Tavrn.Node", "wwwroot/index.html"], release.Package.Files.Select(file => file.Path));
    }

    [Fact]
    public void Check_OfAChangedManifest_IsRefused()
    {
        _releases.Publish("1.2.3");
        byte[] changed = _releases.Manifest;
        changed[^3] ^= 1;

        Assert.Equal(ReleaseProblem.WrongSignature, _releases.Trust.Check(changed, _releases.Signature, out _));
    }

    [Fact]
    public void Check_WithTheKeyOfSomebodyElse_IsRefused()
    {
        using var others = new TestReleases();
        others.Publish("1.2.3");

        Assert.Equal(ReleaseProblem.WrongSignature, _releases.Trust.Check(others.Manifest, others.Signature, out _));
    }

    [Fact]
    public void Check_WithoutAnyKey_IsRefused()
    {
        _releases.Publish("1.2.3");
        var nobody = new ReleaseTrust(TestReleases.Program, []);

        Assert.False(nobody.HasKeys);
        Assert.Equal(ReleaseProblem.WrongSignature, nobody.Check(_releases.Manifest, _releases.Signature, out _));
    }

    [Theory]
    [InlineData(2, "tavrn-node", "1.0.0", "linux-x64", ReleaseProblem.NotUnderstood)]
    [InlineData(1, "tavrn-coordinator", "1.0.0", "linux-x64", ReleaseProblem.NotUnderstood)]
    [InlineData(1, "tavrn-node", "../1.0", "linux-x64", ReleaseProblem.NotUnderstood)]
    [InlineData(1, "tavrn-node", "1.0.0", "toaster", ReleaseProblem.NotForThisSystem)]
    public void Check_OfAnUnsuitableRelease_IsRefused(
        int format,
        string program,
        string version,
        string system,
        ReleaseProblem expected)
    {
        var package = new ReleasePackage(system, "file", 1, "", "start", []);
        _releases.Sign(new ReleaseManifest(format, program, version, new TestClock().Now, [package]));

        Assert.Equal(expected, _releases.Trust.Check(_releases.Manifest, _releases.Signature, out Release? release));
        Assert.Null(release);
    }

    [Fact]
    public void Check_OfSomethingUnreadable_IsRefused()
    {
        (byte[] manifest, byte[] signature) = _releases.SignText("hello");

        Assert.Equal(ReleaseProblem.NotUnderstood, _releases.Trust.Check(manifest, signature, out _));
    }

    public void Dispose()
    {
        _releases.Dispose();
    }
}
