using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Tavrn.Hosting.Storage;

/// <summary>Settings of SQLite itself.</summary>
internal static class SqliteEngine
{
    // From sqlite3.h. Connections do not lock themselves any more, which SQLite otherwise does with every value that is
    // read. This is safe, because each connection is only used by one thread at a time.
    private const int OneThreadPerConnection = 2;

    // Counts all memory that SQLite uses, and locks for that. Nobody looks at the number.
    private const int CountMemory = 9;
    private const int Off = 0;

    private const int LongestWaitMs = 5000;

    private static readonly bool s_isPrepared = Configure();

    /// <summary>
    /// Makes the settings that count for the whole program. Must run before the first connection is opened. Running it
    /// again does nothing.
    /// </summary>
    /// <returns>False if SQLite was already in use, so that it continues with its normal settings.</returns>
    public static bool Prepare()
    {
        return s_isPrepared;
    }

    /// <summary>
    /// Lets a connection wait a few seconds when another program, such as a backup tool, has locked the database.
    /// </summary>
    public static void WaitForOthers(SqliteConnection connection)
    {
        int result = raw.sqlite3_busy_timeout(connection.Handle!, LongestWaitMs);
        SqliteException.ThrowExceptionForRC(result, connection.Handle);
    }

    private static bool Configure()
    {
        Batteries_V2.Init();
        return raw.sqlite3_config(OneThreadPerConnection) == raw.SQLITE_OK
            && raw.sqlite3_config(CountMemory, Off) == raw.SQLITE_OK;
    }
}
