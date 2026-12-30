using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Logging;

namespace Tavrn.Hosting.Logging;

/// <summary>
/// Writes log lines to the console and to one file per day, and deletes files that are too old.
/// </summary>
/// <remarks>
/// It has its own thread, so a slow disk never holds up the code that logs. The last lines are written before
/// the program ends.
/// </remarks>
internal sealed class LogWriter : IDisposable
{
    private const int QueueLength = 1024;

    // A normal day needs a few kilobytes. The limit stops an error that repeats all day from filling the disk.
    private const long LargestFileBytes = 20 * 1024 * 1024;

    private const string FileNameFormat = "yyyy-MM-dd";
    private const string FileExtension = ".log";

    private readonly BlockingCollection<string> _lines = new(QueueLength);
    private readonly Thread _thread;
    private readonly string _folder;
    private readonly int _keepDays;
    private readonly TimeProvider _time;

    private StreamWriter? _file;
    private DateOnly _fileDay;
    private long _fileBytes;
    private long _droppedLines;

    public LogWriter(string folder, int keepDays, TimeProvider time)
    {
        _folder = folder;
        _keepDays = keepDays;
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
        _file?.Dispose();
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
                Flush();
            }
        }

        Flush();
    }

    private void Write(string line)
    {
        WriteToConsole(line);

        try
        {
            OpenFileOfToday();
            WriteToFile(line);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // For example a full disk. The console still has the line, and the next line tries the file again.
            CloseFile();
        }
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

    /// <summary>Writes the line unless today's file is full. The last line of a full file says so.</summary>
    private void WriteToFile(string line)
    {
        if (_file is null || _fileBytes >= LargestFileBytes)
        {
            return;
        }

        _file.WriteLine(line);

        // Almost all characters of the log are one byte long, so counting them is exact enough.
        _fileBytes += line.Length + Environment.NewLine.Length;
        if (_fileBytes >= LargestFileBytes)
        {
            const string Text = "The log file of today is full. More lines go only to the console.";
            _file.WriteLine(LogLine.Format(_time.GetUtcNow(), LogLevel.Warning, "LogFileFull", Text, error: null));
        }
    }

    private void Flush()
    {
        try
        {
            _file?.Flush();
        }
        catch (IOException)
        {
            CloseFile();
        }
    }

    private void OpenFileOfToday()
    {
        DateOnly today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        if (_file is not null && today == _fileDay)
        {
            return;
        }

        CloseFile();
        string name = today.ToString(FileNameFormat, CultureInfo.InvariantCulture) + FileExtension;
        var stream = new FileStream(
            Path.Combine(_folder, name),
            FileMode.Append,
            FileAccess.Write,
            FileShare.ReadWrite | FileShare.Delete);
        _file = new StreamWriter(stream);
        _fileBytes = stream.Length;
        _fileDay = today;

        DeleteOldFiles(today.AddDays(-_keepDays));
    }

    private void CloseFile()
    {
        try
        {
            _file?.Dispose();
        }
        catch (IOException)
        {
            // Closing writes what is left, which fails again when the disk is full.
        }

        _file = null;
    }

    private void DeleteOldFiles(DateOnly oldestDayToKeep)
    {
        foreach (string path in Directory.EnumerateFiles(_folder, "*" + FileExtension))
        {
            // Files that are not ours are left alone.
            bool isLogFile = DateOnly.TryParseExact(
                Path.GetFileNameWithoutExtension(path),
                FileNameFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly day);

            if (isLogFile && day < oldestDayToKeep)
            {
                TryDelete(path);
            }
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // For example, another program has it open on Windows. Today's file must still be written, and the
            // next day tries again.
        }
    }
}
