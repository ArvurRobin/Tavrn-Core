namespace Tavrn.LoadGenerator;

/// <summary>
/// Collects delays from many threads at once and answers questions such as "how slow was the slowest 1 %".
/// </summary>
/// <remarks>
/// It counts how many delays fall into each step of 0.1 ms instead of storing every single one. A long measurement
/// therefore needs no more memory than a short one, and recording does not disturb what is being measured.
/// </remarks>
internal sealed class DelayStatistics
{
    private const int StepsPerMillisecond = 10;
    private const int LongestMilliseconds = 10_000;

    // The last step collects everything that took longer than the longest delay.
    private readonly long[] _counts = new long[(LongestMilliseconds * StepsPerMillisecond) + 1];

    public void Record(TimeSpan delay)
    {
        double step = Math.Clamp(delay.TotalMilliseconds * StepsPerMillisecond, 0, _counts.Length - 1);
        Interlocked.Increment(ref _counts[(int)step]);
    }

    public long Count()
    {
        long total = 0;
        foreach (ref long count in _counts.AsSpan())
        {
            total += Interlocked.Read(ref count);
        }

        return total;
    }

    /// <summary>
    /// Returns the delay that the given share of all messages did not exceed, rounded up to the next 0.1 ms.
    /// </summary>
    /// <param name="share">0.5 for the typical delay, 0.99 to leave out the slowest 1 in 100.</param>
    public TimeSpan Percentile(double share)
    {
        long wanted = (long)Math.Ceiling(Count() * share);
        if (wanted == 0)
        {
            return TimeSpan.Zero;
        }

        long seen = 0;
        int step = 0;
        while (step < _counts.Length - 1)
        {
            seen += Interlocked.Read(ref _counts[step]);
            if (seen >= wanted)
            {
                break;
            }

            step++;
        }

        return TimeSpan.FromMilliseconds((step + 1.0) / StepsPerMillisecond);
    }
}
