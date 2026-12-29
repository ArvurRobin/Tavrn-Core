using System.Globalization;

namespace Tavrn.LoadGenerator;

/// <summary>The outcome of one measurement.</summary>
/// <param name="Expected">Every message should reach every connection, so this is sent times connections.</param>
internal sealed record LoadResult(
    long Sent,
    long Received,
    long Expected,
    TimeSpan TypicalDelay,
    TimeSpan SlowestInHundred,
    UsageResult? Usage)
{
    public bool IsComplete => Received == Expected;

    public string ToReport()
    {
        string report = string.Create(CultureInfo.InvariantCulture, $"""
            Messages sent:      {Sent}
            Messages received:  {Received} of {Expected}
            Delay, typical:     {TypicalDelay.TotalMilliseconds:F1} ms
            Delay, 1 in 100:    {SlowestInHundred.TotalMilliseconds:F1} ms or more
            """);

        if (Usage is not null)
        {
            report += string.Create(CultureInfo.InvariantCulture, $"""

                Memory:             {Usage.MemoryMegabytes:F0} MB
                CPU:                {Usage.CpuPercentOfOneCore:F1} % of one core
                """);
        }

        return report;
    }
}
