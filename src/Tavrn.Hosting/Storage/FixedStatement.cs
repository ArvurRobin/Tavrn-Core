using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// One SQL statement without values and without a result, such as "COMMIT", that is prepared once and run often.
/// </summary>
/// <remarks>
/// The writer runs two of these around every change. Talking to SQLite directly here needs no memory per run,
/// where the usual command object measured about 150 bytes and twice the time.
/// </remarks>
internal sealed class FixedStatement : IDisposable
{
    private readonly sqlite3 _database;
    private readonly sqlite3_stmt _statement;

    /// <param name="connection">An open connection, which must stay open longer than this statement.</param>
    /// <param name="sql">Exactly one statement.</param>
    /// <exception cref="SqliteException">The statement is not valid SQL.</exception>
    public FixedStatement(SqliteConnection connection, string sql)
    {
        _database = connection.Handle!;
        int result = raw.sqlite3_prepare_v2(_database, sql, out _statement);
        SqliteException.ThrowExceptionForRC(result, _database);
    }

    /// <exception cref="SqliteException">SQLite could not run it, for example because the disk is full.</exception>
    public void Run()
    {
        raw.sqlite3_step(_statement);

        // Makes the statement ready for its next run, and reports the error of this run if there was one.
        int result = raw.sqlite3_reset(_statement);
        SqliteException.ThrowExceptionForRC(result, _database);
    }

    public void Dispose()
    {
        _statement.Dispose();
    }
}
