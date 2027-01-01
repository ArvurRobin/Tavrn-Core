using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Tavrn.Hosting.Storage;

/// <summary>Copies a database while a program is using it.</summary>
/// <remarks>
/// SQLite starts a copy over whenever another connection writes in between. That cannot happen here: an open read
/// transaction holds the database as it was at one moment, and the writer continues beside it.
/// </remarks>
public static class DatabaseCopy
{
    // 1 MB. Between two parts, the copy can be cancelled.
    private const int PagesAtOnce = 256;

    /// <summary>Writes a copy that is complete in one file.</summary>
    /// <param name="databaseFile">The database, which may be in use.</param>
    /// <param name="copyFile">Where the copy goes. An existing file is replaced.</param>
    /// <param name="cancellationToken">Gives up. The unfinished copy stays, and the caller deletes it.</param>
    /// <exception cref="SqliteException">For example because the disk is full.</exception>
    public static void Create(string databaseFile, string copyFile, CancellationToken cancellationToken)
    {
        // Creates an empty file that only this account can read. SQLite fills it.
        DurableFile.Replace(copyFile, []);
        using SqliteConnection source = Connect(databaseFile, SqliteOpenMode.ReadOnly);
        using SqliteConnection copy = Connect(copyFile, SqliteOpenMode.ReadWrite);

        // The transaction only begins to hold the database with its first query.
        source.Run("BEGIN");
        source.ReadValue("SELECT COUNT(*) FROM sqlite_schema");
        CopyPages(source, copy, cancellationToken);
        source.Run("COMMIT");

        // The copy takes over the mode with an extra file for changes. A single file is easier to handle.
        copy.ReadValue("PRAGMA journal_mode = DELETE");
    }

    /// <summary>Tells whether SQLite finds no damage anywhere in the file.</summary>
    public static bool IsIntact(string databaseFile)
    {
        try
        {
            using SqliteConnection connection = Connect(databaseFile, SqliteOpenMode.ReadOnly);
            return connection.ReadValue("PRAGMA integrity_check(1)") is "ok";
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    private static void CopyPages(SqliteConnection source, SqliteConnection copy, CancellationToken cancellationToken)
    {
        using sqlite3_backup backup = raw.sqlite3_backup_init(copy.Handle!, "main", source.Handle!, "main");
        if (backup.IsInvalid)
        {
            SqliteException.ThrowExceptionForRC(raw.sqlite3_errcode(copy.Handle!), copy.Handle!);
        }

        int result;
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            result = raw.sqlite3_backup_step(backup, PagesAtOnce);
        }
        while (result == raw.SQLITE_OK);

        if (result != raw.SQLITE_DONE)
        {
            SqliteException.ThrowExceptionForRC(result, copy.Handle!);
        }
    }

    private static SqliteConnection Connect(string path, SqliteOpenMode mode)
    {
        var settings = new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false };
        var connection = new SqliteConnection(settings.ConnectionString);
        connection.Open();
        return connection;
    }
}
