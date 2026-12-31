using System.Security.Cryptography;

namespace Tavrn.Client;

/// <summary>
/// How long to wait before connecting again. The wait grows with each failed try, and part of it is random: after a
/// restart of the Node, all apps would otherwise come back in the same moment.
/// </summary>
internal static class ReconnectWait
{
    private const int FirstMs = 1_000;
    private const int LongestMs = 60_000;
    private const int MostDoublings = 6;

    /// <param name="failedTries">How many tries in a row have failed. Zero right after a connection was lost.</param>
    public static TimeSpan Choose(int failedTries)
    {
        int most = Math.Min(LongestMs, FirstMs << Math.Min(failedTries, MostDoublings));
        return TimeSpan.FromMilliseconds(RandomNumberGenerator.GetInt32(most / 2, most + 1));
    }
}
