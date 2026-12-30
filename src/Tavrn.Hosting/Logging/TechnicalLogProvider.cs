using Microsoft.Extensions.Logging;

namespace Tavrn.Hosting.Logging;

/// <summary>
/// The technical log: what the program did, how long it took and what failed. It never contains message
/// content, names, keys or IP addresses.
/// </summary>
public sealed class TechnicalLogProvider : ILoggerProvider
{
    private readonly LogWriter _writer;
    private readonly TimeProvider _time;

    /// <summary>Starts the log.</summary>
    /// <param name="folder">Where the log files are written. It must exist.</param>
    /// <param name="keepDays">Files older than this many days are deleted.</param>
    /// <param name="time">The clock, which tests replace.</param>
    public TechnicalLogProvider(string folder, int keepDays, TimeProvider time)
    {
        _writer = new LogWriter(folder, keepDays, time);
        _time = time;
    }

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        return new TechnicalLogger(categoryName, _writer, _time);
    }

    /// <summary>Writes the last lines and closes the file.</summary>
    public void Dispose()
    {
        _writer.Dispose();
    }
}
