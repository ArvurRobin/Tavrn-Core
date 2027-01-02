using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.Sqlite;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// The program's SQLite database: one writer that works through a queue, and a few connections for reading.
/// </summary>
public sealed class Database : IAsyncDisposable
{
    private const int ReaderCount = 3;
    private const long CommonSource = 0;

    // WAL lets readers continue while the writer writes. FULL makes a confirmed change survive a power cut.
    // secure_delete overwrites deleted content instead of only marking its space as free.
    // journal_size_limit shrinks the WAL file back to 4 MB after a long read made it grow.
    private const string WriterSetup = """
        PRAGMA journal_mode = WAL;
        PRAGMA synchronous = FULL;
        PRAGMA secure_delete = ON;
        PRAGMA foreign_keys = ON;
        PRAGMA journal_size_limit = 4194304;
        """;

    private const string DoNotWaitForDisk = "PRAGMA synchronous = OFF";

    private readonly DatabaseWriter _writer;
    private readonly DatabaseReaders _readers;

    private Database(SqliteConnection writerConnection, DatabaseReaders readers, long schemaVersion)
    {
        _writer = new DatabaseWriter(writerConnection, () => Saved?.Invoke());
        _readers = readers;
        SchemaVersion = schemaVersion;
    }

    /// <summary>
    /// Tells that changes are now safely on disk, once for all changes that were saved together. It runs on the
    /// writer's thread, so whoever listens must be quick, must not throw, and does the actual work elsewhere.
    /// </summary>
    public event Action? Saved;

    /// <summary>The number of the newest schema change the database contains.</summary>
    public long SchemaVersion { get; }

    /// <summary>Opens the database, creates it if it is missing and applies new schema changes.</summary>
    /// <param name="path">The database file.</param>
    /// <param name="changes">All schema changes the program knows, in order.</param>
    /// <param name="time">The clock, which tests replace.</param>
    /// <param name="database">The open database.</param>
    /// <returns>
    /// False if the file was written by a newer version of the program. It is left untouched then.
    /// </returns>
    /// <exception cref="SqliteException">The file is damaged or cannot be opened.</exception>
    public static bool TryOpen(
        string path,
        IReadOnlyList<SchemaChange> changes,
        TimeProvider time,
        [NotNullWhen(true)] out Database? database)
    {
        return TryOpen(path, changes, time, waitsForDisk: true, out database);
    }

    /// <summary>
    /// Makes a change and returns its result once it is safely on disk. If the change throws, it is undone
    /// alone and the error is passed on.
    /// </summary>
    /// <param name="change">Runs on the writer's connection. It must not start a transaction of its own.</param>
    /// <param name="cancellationToken">Only checked before. A queued change is always run.</param>
    public ValueTask<T> WriteAsync<T>(Func<SqliteConnection, T> change, CancellationToken cancellationToken)
    {
        return _writer.WriteAsync(CommonSource, change, cancellationToken);
    }

    /// <summary>
    /// Makes a change for one source, such as one of many groups that share the program. All sources have their turn
    /// one after the other, so one that sends very many changes does not hold up the others.
    /// </summary>
    /// <param name="source">A number for the source. 0 stands for everything without one.</param>
    /// <param name="change">Runs on the writer's connection. It must not start a transaction of its own.</param>
    /// <param name="cancellationToken">Only checked before. A queued change is always run.</param>
    public ValueTask<T> WriteAsync<T>(
        long source,
        Func<SqliteConnection, T> change,
        CancellationToken cancellationToken)
    {
        return _writer.WriteAsync(source, change, cancellationToken);
    }

    /// <summary>Runs a query on a connection that can only read.</summary>
    public ValueTask<T> ReadAsync<T>(Func<SqliteConnection, T> query, CancellationToken cancellationToken)
    {
        return _readers.ReadAsync(query, cancellationToken);
    }

    /// <summary>Saves what is still waiting and closes the database.</summary>
    public async ValueTask DisposeAsync()
    {
        // Readers close first, so that the writer is the last connection and SQLite tidies up its extra files.
        await _readers.DisposeAsync();
        await _writer.DisposeAsync();
    }

    /// <summary>
    /// Opens the database like the public method, but tests may skip waiting for the disk, which takes most of their
    /// time. Programs must always wait, or a power cut could lose changes that were already confirmed. That is why they
    /// cannot call this.
    /// </summary>
    internal static bool TryOpen(
        string path,
        IReadOnlyList<SchemaChange> changes,
        TimeProvider time,
        bool waitsForDisk,
        [NotNullWhen(true)] out Database? database)
    {
        SqliteEngine.Prepare();
        LastingConnection writerConnection = Connect(path, SqliteOpenMode.ReadWriteCreate);
        var readerConnections = new List<LastingConnection>(ReaderCount);
        try
        {
            writerConnection.Run(WriterSetup);
            if (!waitsForDisk)
            {
                writerConnection.Run(DoNotWaitForDisk);
            }

            if (!SchemaUpdater.TryApply(writerConnection, changes, time))
            {
                writerConnection.Dispose();
                database = null;
                return false;
            }

            long schemaVersion = SchemaUpdater.ReadVersion(writerConnection);
            writerConnection.StartKeepingStatements();
            while (readerConnections.Count < ReaderCount)
            {
                LastingConnection reader = Connect(path, SqliteOpenMode.ReadOnly);
                reader.StartKeepingStatements();
                readerConnections.Add(reader);
            }

            database = new Database(writerConnection, new DatabaseReaders([.. readerConnections]), schemaVersion);
            return true;
        }
        catch
        {
            // Whatever went wrong, no connection may stay open: Windows would keep the file locked.
            readerConnections.ForEach(connection => connection.Dispose());
            writerConnection.Dispose();
            throw;
        }
    }

    private static LastingConnection Connect(string path, SqliteOpenMode mode)
    {
        var settings = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            // The database keeps exactly the connections it opens here, so the library's own pool is not needed.
            Pooling = false,
        };

        var connection = new LastingConnection(settings.ConnectionString);
        connection.Open();
        return connection;
    }
}
