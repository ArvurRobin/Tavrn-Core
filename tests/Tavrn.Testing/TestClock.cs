namespace Tavrn.Testing;

/// <summary>A clock that shows the time a test sets.</summary>
public sealed class TestClock : TimeProvider
{
    /// <summary>The time the clock shows. It only moves when a test changes it.</summary>
    public DateTimeOffset Now { get; set; } = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow()
    {
        return Now;
    }

    /// <inheritdoc />
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>Follows the clock as well, so that measured durations are the ones the test sets.</summary>
    public override long GetTimestamp()
    {
        return Now.Ticks;
    }
}
