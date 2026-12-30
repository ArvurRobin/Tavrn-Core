using System.Globalization;
using Microsoft.Extensions.Logging;

namespace Tavrn.Hosting.Logging;

/// <summary>Turns log messages of one part of the program into lines of the technical log.</summary>
internal sealed class TechnicalLogger : ILogger
{
    private const string OwnCategoryStart = "Tavrn";

    private readonly string _category;
    private readonly bool _isOwnCode;
    private readonly LogWriter _writer;
    private readonly TimeProvider _time;

    public TechnicalLogger(string category, LogWriter writer, TimeProvider time)
    {
        _category = category;
        _isOwnCode = category.StartsWith(OwnCategoryStart, StringComparison.Ordinal);
        _writer = writer;
        _time = time;
    }

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    /// <summary>Libraries by others are logged only when something goes wrong.</summary>
    public bool IsEnabled(LogLevel logLevel)
    {
        return logLevel != LogLevel.None && logLevel >= (_isOwnCode ? LogLevel.Information : LogLevel.Warning);
    }

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
        {
            return;
        }

        string name;
        string text;
        if (_isOwnCode)
        {
            // Tavrn's own messages come from a fixed list with fixed fields, so their text is safe to store.
            name = eventId.Name ?? _category;
            text = formatter(state, null);
        }
        else
        {
            // A library might put an address or a name into its text. Only the kind of message is stored.
            string eventName = eventId.Name ?? eventId.Id.ToString(CultureInfo.InvariantCulture);
            name = $"{_category}/{eventName}";
            text = "";
        }

        _writer.Add(LogLine.Format(_time.GetUtcNow(), logLevel, name, text, exception));
    }
}
