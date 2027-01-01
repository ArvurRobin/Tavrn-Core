namespace Tavrn.Hosting.Updates;

/// <summary>Where an update stands. It survives a power cut, so that the next start knows what to do.</summary>
public sealed record UpdateState
{
    /// <summary>The downloaded version in use. Nothing if it is still the one that was installed by hand.</summary>
    public string? Current { get; init; }

    /// <summary>The version that starts next. Before, the database was copied.</summary>
    public string? Next { get; init; }

    /// <summary>True from the first start of the next version until it has shown that it works.</summary>
    public bool IsTrying { get; init; }

    /// <summary>The last version that did not work. It is not installed again by itself.</summary>
    public string? Failed { get; init; }
}
