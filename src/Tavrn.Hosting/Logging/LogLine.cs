using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Tavrn.Hosting.Logging;

/// <summary>Builds one line of the technical log.</summary>
internal static class LogLine
{
    public static string Format(DateTimeOffset time, LogLevel level, string name, string text, Exception? error)
    {
        string separator = text.Length > 0 ? " " : "";
        string line = string.Create(
            CultureInfo.InvariantCulture,
            $"{time.UtcDateTime:yyyy-MM-dd'T'HH:mm:ss.fff'Z'} {LevelName(level)} {name}{separator}{text}");

        return error is null ? line : line + Describe(error);
    }

    /// <summary>
    /// Returns only the kind of error and where it happened. The error's own text is left out, because it can
    /// contain what a user typed, a file name or an address. The error number of SQLite is safe, and it is the
    /// only way to tell a full disk from a damaged file.
    /// </summary>
    private static string Describe(Exception error)
    {
        var description = new StringBuilder();
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            description.AppendLine().Append("    ").Append(current.GetType().FullName);
            if (current is SqliteException databaseError)
            {
                description.Append(CultureInfo.InvariantCulture, $" (SQLite error {databaseError.SqliteErrorCode})");
            }

            description.AppendLine().Append(current.StackTrace);
        }

        return description.ToString();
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
