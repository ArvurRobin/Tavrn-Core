using System.Globalization;

namespace Tavrn.LoadGenerator;

/// <summary>What to measure, as given on the command line.</summary>
internal sealed record LoadOptions(
    Uri Address,
    int Connections,
    int MessagesPerSecond,
    TimeSpan Duration,
    int? ProcessId)
{
    public const string Usage = """
        Usage: Tavrn.LoadGenerator <address> <connections> <messages per second> <seconds> [process ID]

          address      Where to connect, for example ws://127.0.0.1:8080/connect
          process ID   Also measures the memory and CPU of this program on the same machine

        Example: Tavrn.LoadGenerator ws://127.0.0.1:8080/connect 200 10 30 4711
        """;

    /// <summary>Returns nothing if the arguments make no sense.</summary>
    public static LoadOptions? Parse(string[] arguments)
    {
        if (arguments.Length is < 4 or > 5)
        {
            return null;
        }

        if (!Uri.TryCreate(arguments[0], UriKind.Absolute, out Uri? address) || address.Scheme is not ("ws" or "wss"))
        {
            return null;
        }

        if (!TryParsePositive(arguments[1], out int connections)
            || !TryParsePositive(arguments[2], out int messagesPerSecond)
            || !TryParsePositive(arguments[3], out int seconds))
        {
            return null;
        }

        int? processId = null;
        if (arguments.Length == 5)
        {
            if (!TryParsePositive(arguments[4], out int parsedId))
            {
                return null;
            }

            processId = parsedId;
        }

        return new LoadOptions(address, connections, messagesPerSecond, TimeSpan.FromSeconds(seconds), processId);
    }

    private static bool TryParsePositive(string text, out int number)
    {
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number > 0;
    }
}
