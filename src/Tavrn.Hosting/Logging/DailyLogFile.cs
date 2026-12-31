using System.Globalization;
using Microsoft.Extensions.Logging;

namespace Tavrn.Hosting.Logging;

/// <summary>
/// The files of the technical log, one per day. It deletes those that are too old. A disk that fails never stops the
/// program: the lines are lost then, and the next one tries again.
/// </summary>
/// <remarks>Only for one thread at a time.</remarks>
internal sealed class DailyLogFile : IDisposable
{
    // A normal day needs a few kilobytes. The limit stops an error that repeats all day from filling the disk.
    private const long LargestFileBytes = 20 * 1024 * 1024;

    private const string FileNameFormat = "yyyy-MM-dd";
    private const string FileExtension = ".log";

    private readonly string _folder;
    private readonly int _keepDays;
    private readonly TimeProvider _time;

    private StreamWriter? _file;
    private DateOnly _day;
    private long _bytes;

    public DailyLogFile(string folder, int keepDays, TimeProvider time)
    {
        _folder = folder;
        _keepDays = keepDays;
        _time = time;
    }

    /// <summary>Adds a line, which is on disk only after <see cref="Flush"/>.</summary>
    public void Write(string line)
    {
        try
        {
            OpenFileOfToday();
            WriteUnlessFull(line);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // For example a full disk. The console still has the line, and the next line tries the file again.
            Dispose();
        }
    }

    public void Flush()
    {
        try
        {
            _file?.Flush();
        }
        catch (IOException)
        {
            Dispose();
        }
    }

    /// <summary>Closes the file. The next line would open it again.</summary>
    public void Dispose()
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

    private void OpenFileOfToday()
    {
        DateOnly today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        if (_file is not null && today == _day)
        {
            return;
        }

        Dispose();
        string name = today.ToString(FileNameFormat, CultureInfo.InvariantCulture) + FileExtension;
        var stream = new FileStream(
            Path.Combine(_folder, name),
            FileMode.Append,
            FileAccess.Write,
            FileShare.ReadWrite | FileShare.Delete);
        _file = new StreamWriter(stream);
        _bytes = stream.Length;
        _day = today;

        DeleteOldFiles(today.AddDays(-_keepDays));
    }

    /// <summary>Writes the line unless today's file is full. The last line of a full file says so.</summary>
    private void WriteUnlessFull(string line)
    {
        if (_file is null || _bytes >= LargestFileBytes)
        {
            return;
        }

        _file.WriteLine(line);

        // Almost all characters of the log are one byte long, so counting them is exact enough.
        _bytes += line.Length + Environment.NewLine.Length;
        if (_bytes >= LargestFileBytes)
        {
            const string Text = "The log file of today is full. More lines go only to the console.";
            _file.WriteLine(LogLine.Format(_time.GetUtcNow(), LogLevel.Warning, "LogFileFull", Text, error: null));
        }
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
