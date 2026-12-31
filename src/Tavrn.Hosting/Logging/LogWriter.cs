using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Logging;

namespace Tavrn.Hosting.Logging;

/// <summary>Writes log lines to the console and to the file of the day.</summary>
/// <remarks>
/// It has its own thread, so a slow disk never holds up the code that logs. The last lines are written before
/// the program ends.
/// </remarks>
internal sealed class LogWriter : IDisposable
{
    private const int QueueLength = 1024;

    private readonly BlockingCollection<string> _lines = new(QueueLength);
    private readonly Thread _thread;
    private readonly DailyLogFile _file;
    private readonly TimeProvider _time;
    private long _droppedLines;

    public LogWriter(string folder, int keepDays, TimeProvider time)
    {
        _file = new DailyLogFile(folder, keepDays, time);
        _time = time;
        _thread = new Thread(WriteLines) { IsBackground = true, Name = "Technical log" };
        _thread.Start();
    }

    /// <summary>Never waits. If the queue is full, the line is dropped and counted.</summary>
    public void Add(string line)
    {
        try
        {
            if (!_lines.TryAdd(line))
            {
                Interlocked.Increment(ref _droppedLines);
            }
        }
        catch (InvalidOperationException)
        {
            // The program is ending and the log is already closed.
        }
    }

    public void Dispose()
    {
        _lines.CompleteAdding();
        _thread.Join();
        _file.Dispose();
        _lines.Dispose();
    }

    private void WriteLines()
    {
        foreach (string line in _lines.GetConsumingEnumerable())
        {
            long dropped = Interlocked.Exchange(ref _droppedLines, 0);
            if (dropped > 0)
            {
                string text = string.Create(CultureInfo.InvariantCulture, $"{dropped} log lines were dropped.");
                Write(LogLine.Format(_time.GetUtcNow(), LogLevel.Warning, "LogLinesDropped", text, error: null));
            }

            Write(line);

            // Writing to disk once for all waiting lines is much cheaper than once per line.
            if (_lines.Count == 0)
            {
                _file.Flush();
            }
        }

        _file.Flush();
    }

    private void Write(string line)
    {
        WriteToConsole(line);
        _file.Write(line);
    }

    private static void WriteToConsole(string line)
    {
        try
        {
            Console.Out.WriteLine(line);
        }
        catch (IOException)
        {
            // For example, the output goes to a file on a full disk. An error that leaves this thread would end
            // the whole program, and a lost line is never worth that.
        }
    }
}
