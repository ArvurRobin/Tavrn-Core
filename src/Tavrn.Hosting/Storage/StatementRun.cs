using Microsoft.Data.Sqlite;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// One use of a text with SQL. At its end, the prepared statements are kept if the connection does that.
/// </summary>
internal ref struct StatementRun : IDisposable
{
    private readonly PreparedStatements? _kept;
    private bool _hasSucceeded;

    public StatementRun(SqliteConnection connection, string sql)
    {
        _kept = (connection as LastingConnection)?.Statements;
        if (_kept is null)
        {
            SqliteEngine.WaitForOthers(connection);
        }

        Sql = _kept?.Take(sql) ?? new PreparedSql(connection, sql, isKept: _kept is not null);
    }

    public PreparedSql Sql { get; }

    /// <summary>
    /// Returns the statement whose rows are wanted, which is the last one. Those before it run to their end.
    /// </summary>
    public readonly SqliteStatement Start(ReadOnlySpan<(string Name, SqliteValue Value)> values)
    {
        SqliteStatement statement = Sql.First;
        statement.SetValues(values);
        for (int i = 1; Sql.Find(i) is SqliteStatement next; i++)
        {
            statement.Run();
            statement = next;
            statement.SetValues(values);
        }

        return statement;
    }

    /// <summary>Without this, something has failed, and the statements are not used again.</summary>
    public void Succeed()
    {
        _hasSucceeded = true;
    }

    public readonly void Dispose()
    {
        if (_kept is null)
        {
            Sql.Dispose();
        }
        else if (_hasSucceeded)
        {
            Sql.Reset();
            _kept.Return(Sql);
        }
        else
        {
            _kept.Drop(Sql);
        }
    }
}
