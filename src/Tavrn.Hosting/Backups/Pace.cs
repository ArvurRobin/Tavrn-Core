using System.Diagnostics;

namespace Tavrn.Hosting.Backups;

/// <summary>
/// Spreads long work over time, so that a backup never takes the processor away from the people who chat meanwhile.
/// </summary>
/// <remarks>
/// A low priority would not be enough: on a machine with one core, the work would still fill every gap, and Linux
/// ignores the priority of a single thread in .NET.
/// </remarks>
public sealed class Pace
{
    // Shorter pauses would be inexact, and waking up costs something as well.
    private static readonly TimeSpan s_step = TimeSpan.FromMilliseconds(5);

    private readonly double _restFactor;
    private readonly CancellationToken _cancellationToken;
    private long _workingSince = Stopwatch.GetTimestamp();

    /// <param name="share">The part of one processor core that the work may take, from above 0 to 1.</param>
    /// <param name="cancellationToken">Lets the work end at the next step.</param>
    public Pace(double share, CancellationToken cancellationToken)
    {
        _restFactor = (1 / share) - 1;
        _cancellationToken = cancellationToken;
    }

    /// <summary>For work that nobody else waits behind.</summary>
    public static Pace WithoutRest(CancellationToken cancellationToken)
    {
        return new Pace(share: 1, cancellationToken);
    }

    /// <summary>Call this between small steps of the work. It rests as long as needed.</summary>
    /// <exception cref="OperationCanceledException">The work must end.</exception>
    public void Continue()
    {
        Rest();
        _cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>The same for places where no exception may be thrown.</summary>
    /// <returns>False if the work must end.</returns>
    internal bool Rest()
    {
        TimeSpan worked = Stopwatch.GetElapsedTime(_workingSince);
        if (_restFactor > 0 && worked >= s_step)
        {
            _cancellationToken.WaitHandle.WaitOne(worked * _restFactor);
            _workingSince = Stopwatch.GetTimestamp();
        }

        return !_cancellationToken.IsCancellationRequested;
    }
}
