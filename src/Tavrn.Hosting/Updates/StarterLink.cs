using Tavrn.Hosting.Storage;

namespace Tavrn.Hosting.Updates;

/// <summary>The side of the program that talks to its <see cref="Starter"/>.</summary>
public static class StarterLink
{
    /// <summary>With this argument, the starter tells the program that it was started by it.</summary>
    public const string StartedArgument = "--started";

    /// <summary>With this argument, the program lets nobody in until it hears "open".</summary>
    public const string ClosedArgument = "--closed";

    /// <summary>The program ends with this code when another version is prepared, which starts then.</summary>
    public const int UpdateExitCode = 3;

    internal const string OpenMessage = "open";

    /// <summary>Listens to the starter.</summary>
    /// <param name="open">Called when people may come in.</param>
    /// <param name="stop">Called when the program must end, also because the starter itself has ended.</param>
    public static void Listen(Action open, Action stop)
    {
        // Reading from the console blocks, so it gets its own thread. It ends with the program.
        var thread = new Thread(() => Read(open, stop)) { IsBackground = true, Name = "Starter" };
        thread.Start();
    }

    /// <summary>Tells the starter that the program works.</summary>
    public static void ReportReady(DataFolder dataFolder)
    {
        File.WriteAllBytes(new UpdateFiles(dataFolder).ReadyFile, []);
    }

    private static void Read(Action open, Action stop)
    {
        using var input = new StreamReader(Console.OpenStandardInput());
        while (input.ReadLine() is string message)
        {
            if (message == OpenMessage)
            {
                open();
            }
        }

        stop();
    }
}
