using System.Text;
using Microsoft.Data.Sqlite;

namespace Tavrn.Hosting.Storage;

/// <summary>A text with one or more statements. Each is prepared when it is first needed.</summary>
/// <remarks>Not earlier, because a statement may use a table that the one before it creates.</remarks>
internal sealed class PreparedSql : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly bool _isKept;
    private readonly List<SqliteStatement> _statements = new(capacity: 1);

    // What is not prepared yet.
    private ReadOnlyMemory<byte> _rest;

    /// <param name="connection">An open connection, which must stay open longer than this.</param>
    /// <param name="sql">One or more statements.</param>
    /// <param name="isKept">Whether it will run often.</param>
    public PreparedSql(SqliteConnection connection, string sql, bool isKept)
    {
        _connection = connection;
        _isKept = isKept;
        _rest = Encoding.UTF8.GetBytes(sql);
        Text = sql;
    }

    public string Text { get; }

    /// <summary>Returns the first statement.</summary>
    /// <exception cref="ArgumentException">There is none.</exception>
    public SqliteStatement First => Find(0) ?? throw new ArgumentException("The text contains no SQL.");

    /// <summary>Returns a statement by its place, or nothing if there are not that many.</summary>
    /// <exception cref="SqliteException">It is not valid SQL.</exception>
    public SqliteStatement? Find(int place)
    {
        while (_statements.Count <= place && !_rest.IsEmpty)
        {
            SqliteStatement? next = SqliteStatement.Prepare(_connection, _rest.Span, _isKept, out int length);
            _rest = next is null ? default : _rest[length..];
            if (next is not null)
            {
                _statements.Add(next);
            }
        }

        return place < _statements.Count ? _statements[place] : null;
    }

    /// <summary>Ends the runs of all statements, so that they no longer hold the database.</summary>
    public void Reset()
    {
        foreach (SqliteStatement statement in _statements)
        {
            statement.Reset();
        }
    }

    public void Dispose()
    {
        _statements.ForEach(statement => statement.Dispose());
        _statements.Clear();
    }
}
