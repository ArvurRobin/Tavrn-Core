using System.Text;
using Tavrn.Hosting.Security;
using Tavrn.Hosting.Updates;

namespace Tavrn.Testing;

/// <summary>Publishes releases in a folder, signed with a key that only this test has.</summary>
public sealed class TestReleases : IDisposable
{
    /// <summary>The program that the releases are for.</summary>
    public const string Program = "tavrn-node";

    private readonly TemporaryFolder _folder = new();
    private readonly SigningKey _key = SigningKey.Create();

    /// <summary>Creates the key and an empty folder.</summary>
    public TestReleases()
    {
        Trust = new ReleaseTrust(Program, [_key.PublicKey.ToArray()]);
    }

    /// <summary>Accepts only releases of this test.</summary>
    public ReleaseTrust Trust { get; }

    /// <summary>Holds everything that is published.</summary>
    public string Folder => _folder.Path;

    /// <summary>The description of the newest release.</summary>
    public byte[] Manifest => File.ReadAllBytes(_folder.File(ReleaseSource.ManifestName));

    /// <summary>The signature of the description.</summary>
    public byte[] Signature => File.ReadAllBytes(_folder.File(ReleaseSource.SignatureName));

    /// <summary>Returns the path of the package for this system.</summary>
    public string PackageFile(string version)
    {
        return _folder.File($"{Program}-{version}-{ReleaseTrust.ThisSystem}.tar.gz");
    }

    /// <summary>Publishes a version whose program is only a text, so it cannot be started.</summary>
    public Release Publish(string version)
    {
        return Publish(version, "program " + version);
    }

    /// <summary>Publishes a version.</summary>
    /// <param name="version">For example "1.4.0".</param>
    /// <param name="program">What the file of the program contains, for example a script.</param>
    public Release Publish(string version, string program)
    {
        TestPackage.Write(
            PackageFile(version),
            ("tavrn-node/Tavrn.Node", program),
            ("tavrn-node/wwwroot/index.html", "page"));
        ReleaseManifest manifest = ReleaseBuilder.Describe(Folder, Program, version, new TestClock());
        return Sign(manifest) ?? throw new InvalidOperationException("The release cannot be used.");
    }

    /// <summary>Signs a description, and returns the release if it can be used.</summary>
    public Release? Sign(ReleaseManifest manifest)
    {
        ReleaseBuilder.Sign(Folder, manifest, _key);
        Trust.Check(Manifest, Signature, out Release? release);
        return release;
    }

    /// <summary>Signs any text, as if it were a description.</summary>
    public (byte[] Manifest, byte[] Signature) SignText(string text)
    {
        byte[] content = Encoding.UTF8.GetBytes(text);
        return (content, _key.Sign(content));
    }

    /// <summary>Deletes the key and the folder.</summary>
    public void Dispose()
    {
        _key.Dispose();
        _folder.Dispose();
    }
}
