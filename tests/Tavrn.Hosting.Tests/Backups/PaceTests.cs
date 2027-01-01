using System.Diagnostics;
using Tavrn.Hosting.Backups;
using Xunit;

namespace Tavrn.Hosting.Tests.Backups;

public sealed class PaceTests
{
    [Fact]
    public void Continue_RestsLongerThanItWorks()
    {
        var pace = new Pace(share: 0.1, CancellationToken.None);
        long start = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(start) < TimeSpan.FromMilliseconds(20))
        {
            // Work.
        }

        pace.Continue();

        Assert.True(Stopwatch.GetElapsedTime(start) > TimeSpan.FromMilliseconds(150));
    }

    [Fact]
    public void Continue_WhenCancelled_EndsTheWork()
    {
        var pace = new Pace(share: 0.1, new CancellationToken(canceled: true));

        Assert.Throws<OperationCanceledException>(pace.Continue);
    }
}
