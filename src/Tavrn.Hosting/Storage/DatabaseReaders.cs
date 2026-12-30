using System.Threading.Channels;
using Microsoft.Data.Sqlite;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// A few connections that only read. They keep working while the writer writes, and each is used by one
/// query at a time.
/// </summary>
internal sealed class DatabaseReaders : IAsyncDisposable
{
    private readonly Channel<SqliteConnection> _free = Channel.CreateUnbounded<SqliteConnection>();
    private readonly SqliteConnection[] _connections;

    public DatabaseReaders(SqliteConnection[] connections)
    {
        _connections = connections;
        foreach (SqliteConnection connection in connections)
        {
            _free.Writer.TryWrite(connection);
        }
    }

    /// <summary>Runs a query on the next free connection.</summary>
    public async ValueTask<T> ReadAsync<T>(Func<SqliteConnection, T> query, CancellationToken cancellationToken)
    {
        SqliteConnection connection = await _free.Reader.ReadAsync(cancellationToken);
        try
        {
            return query(connection);
        }
        finally
        {
            _free.Writer.TryWrite(connection);
        }
    }

    /// <summary>Closes the connections. Queries that are still running must have finished before.</summary>
    public async ValueTask DisposeAsync()
    {
        _free.Writer.TryComplete();
        foreach (SqliteConnection connection in _connections)
        {
            await connection.DisposeAsync();
        }
    }
}
