using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// A connection that stays open for as long as the program runs, and therefore keeps its statements ready. Like every
/// connection, it must only be used by one thread at a time.
/// </summary>
internal sealed class LastingConnection : SqliteConnection
{
    // SQLITE_DBCONFIG_ENABLE_QPSG from sqlite3.h.
    private const int PlanWithoutValues = 1007;

    public LastingConnection(string connectionString)
        : base(connectionString)
    {
    }

    /// <summary>The statements that are kept, or nothing before <see cref="StartKeepingStatements"/>.</summary>
    public PreparedStatements? Statements { get; private set; }

    /// <summary>
    /// Must be called once the database is set up. The many statements of the setup run only once, so keeping them
    /// would be a waste.
    /// </summary>
    public void StartKeepingStatements()
    {
        // SQLite otherwise makes a new plan whenever the values change, which costs as much as not keeping anything.
        int result = raw.sqlite3_db_config(Handle!, PlanWithoutValues, 1, out _);
        SqliteException.ThrowExceptionForRC(result, Handle);
        SqliteEngine.WaitForOthers(this);
        Statements = new PreparedStatements();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Before the connection, because they belong to it.
            Statements?.Dispose();
            Statements = null;
        }

        base.Dispose(disposing);
    }
}
