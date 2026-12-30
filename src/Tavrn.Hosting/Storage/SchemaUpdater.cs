using Microsoft.Data.Sqlite;

namespace Tavrn.Hosting.Storage;

/// <summary>Brings the structure of a database up to what the program expects.</summary>
internal static class SchemaUpdater
{
    private const string CreateVersionTable = """
        CREATE TABLE IF NOT EXISTS schema_version (
            number INTEGER NOT NULL PRIMARY KEY,
            name TEXT NOT NULL,
            applied_at INTEGER NOT NULL
        ) STRICT
        """;

    /// <summary>Applies the changes the database does not have yet, each one completely or not at all.</summary>
    /// <returns>False if the database was written by a newer version of the program. Nothing is changed then.</returns>
    public static bool TryApply(SqliteConnection connection, IReadOnlyList<SchemaChange> changes, TimeProvider time)
    {
        SchemaChanges.CheckNumbers(changes);
        Execute(connection, CreateVersionTable);

        long current = ReadVersion(connection);
        if (current > changes.Count)
        {
            return false;
        }

        foreach (SchemaChange change in changes)
        {
            if (change.Number > current)
            {
                Apply(connection, change, time);
            }
        }

        return true;
    }

    public static long ReadVersion(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COALESCE(MAX(number), 0) FROM schema_version";
        return (long)command.ExecuteScalar()!;
    }

    private static void Apply(SqliteConnection connection, SchemaChange change, TimeProvider time)
    {
        // The change and its entry in the list are saved together, so a crash in between cannot apply it twice.
        using SqliteTransaction transaction = connection.BeginTransaction();
        Execute(connection, change.Sql);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO schema_version (number, name, applied_at) VALUES ($number, $name, $appliedAt)";
        command.Parameters.AddWithValue("$number", change.Number);
        command.Parameters.AddWithValue("$name", change.Name);
        command.Parameters.AddWithValue("$appliedAt", time.GetUtcNow().ToUnixTimeMilliseconds());
        command.ExecuteNonQuery();

        transaction.Commit();
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
