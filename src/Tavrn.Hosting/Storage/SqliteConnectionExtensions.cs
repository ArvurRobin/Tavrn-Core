using Microsoft.Data.Sqlite;

namespace Tavrn.Hosting.Storage;

/// <summary>Short forms for what this library does often with a database connection.</summary>
internal static class SqliteConnectionExtensions
{
    /// <summary>Runs statements that have no values and no result.</summary>
    public static void Execute(this SqliteConnection connection, string sql)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
