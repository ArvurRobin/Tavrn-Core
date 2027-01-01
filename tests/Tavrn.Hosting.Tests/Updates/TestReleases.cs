using System.Text;
using Tavrn.Hosting.Security;
using Tavrn.Hosting.Updates;
using Tavrn.Testing;

namespace Tavrn.Hosting.Tests.Updates;

/// <summary>Publishes releases in a folder.</summary>
internal sealed class TestReleases : IDisposable
{
    public const string Program = "tavrn-node";

    private readonly TemporaryFolder _folder = new();
    private readonly SigningKey _key = SigningKey.Create();

    public TestReleases()
    {
        Trust = new ReleaseTrust(Program, [_key.PublicKey.ToArray()]);
    }

    public ReleaseTrust Trust { get; }

    public string Folder => _folder.Path;

    public byte[] Manifest => File.ReadAllBytes(_folder.File(ReleaseSource.ManifestName));

    public byte[] Signature => File.ReadAllBytes(_folder.File(ReleaseSource.SignatureName));

    public string PackageFile(string version)
    {
        return _folder.File($"{Program}-{version}-{ReleaseTrust.ThisSystem}.tar.gz");
    }

    public Release Publish(string version)
    {
        TestPackage.Write(
            PackageFile(version),
            ("tavrn-node/Tavrn.Node", "program " + version),
            ("tavrn-node/wwwroot/index.html", "page"));
        ReleaseManifest manifest = ReleaseBuilder.Describe(Folder, Program, version, new TestClock());
        return Sign(manifest) ?? throw new InvalidOperationException("The release cannot be used.");
    }

    public Release? Sign(ReleaseManifest manifest)
    {
        ReleaseBuilder.Sign(Folder, manifest, _key);
        Trust.Check(Manifest, Signature, out Release? release);
        return release;
    }

    public (byte[] Manifest, byte[] Signature) SignText(string text)
    {
        byte[] content = Encoding.UTF8.GetBytes(text);
        return (content, _key.Sign(content));
    }

    public void Dispose()
    {
        _key.Dispose();
        _folder.Dispose();
    }
}
