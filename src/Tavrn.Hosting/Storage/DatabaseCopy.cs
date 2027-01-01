using Microsoft.Data.Sqlite;
using SQLitePCL;
using Tavrn.Hosting.Backups;

namespace Tavrn.Hosting.Storage;

/// <summary>Copies a database while a program is using it.</summary>
/// <remarks>
/// SQLite starts a copy over whenever another connection writes in between. That cannot happen here: an open read
/// transaction holds the database as it was at one moment, and the writer continues beside it.
/// </remarks>
public static class DatabaseCopy
{
    // A quarter of a MB, which takes less than a millisecond. Between two parts, the copy can rest.
    private const int PagesAtOnce = 64;

    // About as long, counted in steps of SQLite.
    private const int ChecksAtOnce = 1_000;

    /// <summary>Writes a copy that is complete in one file.</summary>
    /// <param name="databaseFile">The database, which may be in use.</param>
    /// <param name="copyFile">Where the copy goes. An existing file is replaced.</param>
    /// <param name="pace">How fast to work. When cancelled, the unfinished copy stays, and the caller deletes it.</param>
    /// <exception cref="SqliteException">For example because the disk is full.</exception>
    public static void Create(string databaseFile, string copyFile, Pace pace)
    {
        // Creates an empty file that only this account can read. SQLite fills it.
        DurableFile.Replace(copyFile, []);
        using SqliteConnection source = Connect(databaseFile, SqliteOpenMode.ReadOnly);
        using SqliteConnection copy = Connect(copyFile, SqliteOpenMode.ReadWrite);

        // A copy that a power cut destroys is made again. Without this, the disk would be busy for a moment, and
        // everyone who writes a message would wait.
        copy.Run("PRAGMA synchronous = OFF");

        // The transaction only begins to hold the database with its first query.
        source.Run("BEGIN");
        source.ReadValue("SELECT COUNT(*) FROM sqlite_schema");
        CopyPages(source, copy, pace);
        source.Run("COMMIT");

        // The copy takes over the mode with an extra file for changes. A single file is easier to handle.
        copy.ReadValue("PRAGMA journal_mode = DELETE");
    }

    /// <summary>Tells whether SQLite finds no damage anywhere in the file.</summary>
    /// <param name="databaseFile">A complete file.</param>
    /// <param name="pace">How fast to work.</param>
    /// <exception cref="OperationCanceledException">The work must end.</exception>
    public static bool IsIntact(string databaseFile, Pace pace)
    {
        try
        {
            using SqliteConnection connection = Connect(databaseFile, SqliteOpenMode.ReadOnly);

            // SQLite calls this all the time. Anything but 0 ends the check.
            raw.sqlite3_progress_handler(connection.Handle!, ChecksAtOnce, _ => pace.Rest() ? 0 : 1, null);
            return connection.ReadValue("PRAGMA integrity_check(1)") is "ok";
        }
        catch (SqliteException)
        {
            pace.Continue();
            return false;
        }
    }

    private static void CopyPages(SqliteConnection source, SqliteConnection copy, Pace pace)
    {
        using sqlite3_backup backup = raw.sqlite3_backup_init(copy.Handle!, "main", source.Handle!, "main");
        if (backup.IsInvalid)
        {
            SqliteException.ThrowExceptionForRC(raw.sqlite3_errcode(copy.Handle!), copy.Handle!);
        }

        int result;
        do
        {
            pace.Continue();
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
