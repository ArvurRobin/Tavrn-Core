using System.Runtime.InteropServices;
using System.Text.Json;
using Tavrn.Hosting.Security;

namespace Tavrn.Hosting.Updates;

/// <summary>Decides whose releases a program installs.</summary>
/// <remarks>
/// The keys are built into the program and cannot be set from outside. Otherwise, whoever can change a setting could
/// bring in any program.
/// </remarks>
public sealed class ReleaseTrust
{
    private readonly string _program;
    private readonly IReadOnlyList<byte[]> _publicKeys;

    /// <param name="program">The program that releases must be for, for example "tavrn-node".</param>
    /// <param name="publicKeys">See <see cref="SigningKey.PublicKey"/>. One of them must have signed.</param>
    public ReleaseTrust(string program, IReadOnlyList<byte[]> publicKeys)
    {
        _program = program;
        _publicKeys = publicKeys;
    }

    /// <summary>False as long as no key exists. Then there are no updates.</summary>
    public bool HasKeys => _publicKeys.Count > 0;

    /// <summary>The system for which this program was built, as releases name it.</summary>
    public static string ThisSystem
    {
        get
        {
            string system = OperatingSystem.IsWindows() ? "win" : "linux";
            return RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? system + "-arm64" : system + "-x64";
        }
    }

    /// <summary>Checks a release.</summary>
    /// <param name="manifest">The content of release.json.</param>
    /// <param name="signature">The content of its signature file.</param>
    /// <param name="release">The release, if it can be used.</param>
    /// <returns>Why it cannot be used.</returns>
    public ReleaseProblem Check(ReadOnlyMemory<byte> manifest, ReadOnlyMemory<byte> signature, out Release? release)
    {
        release = null;

        // Before anything else, so that no stranger's text is ever interpreted.
        if (!_publicKeys.Any(key => SigningKey.IsSignedBy(key, manifest.Span, signature.Span)))
        {
            return ReleaseProblem.WrongSignature;
        }

        ReleaseManifest? content = Read(manifest);
        if (content is null
            || content.Program != _program
            || !ReleaseVersion.TryParse(content.Version, out Version? version))
        {
            return ReleaseProblem.NotUnderstood;
        }

        ReleasePackage? package = content.Packages.FirstOrDefault(package => package.System == ThisSystem);
        if (package is null)
        {
            return ReleaseProblem.NotForThisSystem;
        }

        release = new Release(version, content.PublishedAt, package, manifest, signature);
        return ReleaseProblem.None;
    }

    private static ReleaseManifest? Read(ReadOnlyMemory<byte> manifest)
    {
        try
        {
            ReleaseManifest? content = JsonSerializer.Deserialize(
                manifest.Span,
                UpdateFormat.Default.ReleaseManifest);
            return content?.FormatVersion == ReleaseManifest.CurrentFormat ? content : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
