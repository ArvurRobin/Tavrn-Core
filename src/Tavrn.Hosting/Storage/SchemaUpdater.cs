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

    private const string AddVersion = """
        INSERT INTO schema_version (number, name, applied_at)
        VALUES ($number, $name, $appliedAt)
        """;

    /// <summary>Applies the changes the database does not have yet, each one completely or not at all.</summary>
    /// <returns>False if the database was written by a newer version of the program. Nothing is changed then.</returns>
    public static bool TryApply(SqliteConnection connection, IReadOnlyList<SchemaChange> changes, TimeProvider time)
    {
        SchemaChanges.CheckNumbers(changes);
        connection.Run(CreateVersionTable);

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
        return (long)connection.ReadValue("SELECT COALESCE(MAX(number), 0) FROM schema_version")!;
    }

    private static void Apply(SqliteConnection connection, SchemaChange change, TimeProvider time)
    {
        // The change and its entry in the list are saved together, so a crash in between cannot apply it twice.
        using SqliteTransaction transaction = connection.BeginTransaction();
        connection.Run(change.Sql);
        connection.Run(
            AddVersion,
            ("$number", change.Number),
            ("$name", change.Name),
            ("$appliedAt", time.GetUtcNow().ToUnixTimeMilliseconds()));
        transaction.Commit();
    }
}
