using System.Net.WebSockets;

namespace Tavrn.LoadGenerator;

/// <summary>Puts a program under load and prints how fast it answers and what it needs.</summary>
internal static class Program
{
    private const int Success = 0;
    private const int Failure = 1;

    private static async Task<int> Main(string[] arguments)
    {
        LoadOptions? options = LoadOptions.Parse(arguments);
        if (options is null)
        {
            Console.Error.WriteLine(LoadOptions.Usage);
            return Failure;
        }

        // Ctrl+C ends the measurement early but cleanly.
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, pressed) =>
        {
            pressed.Cancel = true;
            stop.Cancel();
        };

        try
        {
            LoadResult result = await new ChatLoad(options).RunAsync(stop.Token);
            Console.WriteLine(result.ToReport());
            return result.IsComplete ? Success : Failure;
        }
        catch (WebSocketException error)
        {
            Console.Error.WriteLine($"The connection to {options.Address} failed: {error.Message}");
            return Failure;
        }
        catch (ArgumentException error)
        {
            // There is no program with the given process ID.
            Console.Error.WriteLine(error.Message);
            return Failure;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Stopped before the measurement was complete.");
            return Failure;
        }
    }
}
