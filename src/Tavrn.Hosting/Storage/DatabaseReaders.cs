using System.Threading.Channels;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// A few connections that only read. They keep working while the writer writes, and each is used by one
/// query at a time.
/// </summary>
/// <remarks>
/// A query may consist of several statements. They run in one transaction, so that all of them see the database as it
/// was at the same moment, whatever the writer saves in between.
/// </remarks>
internal sealed class DatabaseReaders : IAsyncDisposable
{
    private readonly Channel<Reader> _free = Channel.CreateUnbounded<Reader>();
    private readonly Reader[] _readers;

    public DatabaseReaders(SqliteConnection[] connections)
    {
        _readers = [.. connections.Select(connection => new Reader(connection))];
        foreach (Reader reader in _readers)
        {
            _free.Writer.TryWrite(reader);
        }
    }

    /// <summary>Runs a query on the next free connection.</summary>
    public async ValueTask<T> ReadAsync<T>(Func<SqliteConnection, T> query, CancellationToken cancellationToken)
    {
        Reader reader = await _free.Reader.ReadAsync(cancellationToken);
        try
        {
            return reader.Read(query);
        }
        finally
        {
            _free.Writer.TryWrite(reader);
        }
    }

    /// <summary>Closes the connections. Queries that are still running must have finished before.</summary>
    public async ValueTask DisposeAsync()
    {
        _free.Writer.TryComplete();
        foreach (Reader reader in _readers)
        {
            await reader.DisposeAsync();
        }
    }

    private sealed class Reader(SqliteConnection connection) : IAsyncDisposable
    {
        public T Read<T>(Func<SqliteConnection, T> query)
        {
            connection.Run("BEGIN");
            try
            {
                return query(connection);
            }
            finally
            {
                // After some errors, SQLite has already ended the transaction by itself.
                if (raw.sqlite3_get_autocommit(connection.Handle!) == 0)
                {
                    connection.Run("COMMIT");
                }
            }
        }

        public ValueTask DisposeAsync()
        {
            return connection.DisposeAsync();
        }
    }
}
