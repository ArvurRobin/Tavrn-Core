using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Tavrn.Hosting.Logging;

/// <summary>Builds one line of the technical log.</summary>
internal static class LogLine
{
    public static string Format(DateTimeOffset time, LogLevel level, string name, string text, Exception? error)
    {
        var line = new StringBuilder();
        line.Append(CultureInfo.InvariantCulture, $"{time.UtcDateTime:yyyy-MM-dd'T'HH:mm:ss.fff'Z'} ");
        line.Append(LevelName(level)).Append(' ').Append(name);

        if (text.Length > 0)
        {
            line.Append(' ').Append(text);
        }

        while (error is not null)
        {
            // Only the kind of error and where it happened. The error's own text is left out, because it can
            // contain what a user typed, a file name or an address.
            line.AppendLine().Append("    ").Append(error.GetType().FullName);
            line.AppendLine().Append(error.StackTrace);
            error = error.InnerException;
        }

        return line.ToString();
    }

    private static string LevelName(LogLevel level)
    {
        return level switch
        {
            LogLevel.Trace => "TRACE",
            LogLevel.Debug => "DEBUG",
            LogLevel.Information => "INFO",
            LogLevel.Warning => "WARN",
            LogLevel.Error => "ERROR",
            _ => "FATAL",
        };
    }
}
