using Tavrn.Hosting.Storage;

namespace Tavrn.Hosting.Updates;

/// <summary>What a <see cref="Starter"/> has to know.</summary>
/// <param name="DataFolder">The folder of the program.</param>
/// <param name="Trust">Decides whose releases are accepted.</param>
/// <param name="OwnVersion">The version that was installed by hand, which contains the starter.</param>
/// <param name="OwnPath">The file that starts that version.</param>
/// <param name="Arguments">Are handed on to the program.</param>
public sealed record StarterOptions(
    DataFolder DataFolder,
    ReleaseTrust Trust,
    Version OwnVersion,
    string OwnPath,
    IReadOnlyList<string> Arguments)
{
    /// <summary>A new version that does not work by then counts as broken. Large databases need minutes.</summary>
    public TimeSpan TrialLimit { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>After this time, a program that does not stop by itself is ended.</summary>
    public TimeSpan StopLimit { get; init; } = TimeSpan.FromSeconds(40);
}
