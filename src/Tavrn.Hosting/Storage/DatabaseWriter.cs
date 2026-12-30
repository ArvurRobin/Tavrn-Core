using System.Threading.Channels;
using Microsoft.Data.Sqlite;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// The only place that writes to the database. Changes wait in a queue, and everything that is waiting is
/// saved to disk in one step.
/// </summary>
/// <remarks>
/// SQLite allows one writer at a time. Writing safely to disk is slow per step, not per change, so saving many
/// changes together keeps the Server fast under load without giving up crash safety.
/// </remarks>
internal sealed class DatabaseWriter : IAsyncDisposable
{
    // When the queue is full, callers wait for a free place. A slow disk then slows the senders down instead
    // of filling the memory.
    private const int QueueLength = 1024;
    private const int LargestStep = 256;

    private readonly Channel<PendingWrite> _queue = Channel.CreateBounded<PendingWrite>(
        new BoundedChannelOptions(QueueLength) { SingleReader = true });

    private readonly SqliteConnection _connection;
    private readonly SqliteCommand _begin;
    private readonly SqliteCommand _commit;
    private readonly SqliteCommand _rollback;
    private readonly SqliteCommand _beginChange;
    private readonly SqliteCommand _keepChange;
    private readonly SqliteCommand _undoChange;
    private readonly Task _loop;

    public DatabaseWriter(SqliteConnection connection)
    {
        _connection = connection;
        _begin = Prepare("BEGIN IMMEDIATE");
        _commit = Prepare("COMMIT");
        _rollback = Prepare("ROLLBACK");
        _beginChange = Prepare("SAVEPOINT change");
        _keepChange = Prepare("RELEASE change");
        _undoChange = Prepare("ROLLBACK TO change; RELEASE change");
        _loop = Task.Run(RunAsync);
    }

    /// <summary>
    /// Queues a change and returns its result once it is safely on disk. If the change throws, it is undone
    /// alone and the caller gets the error.
    /// </summary>
    /// <param name="change">Runs on the writer's connection. It must not start a transaction of its own.</param>
    /// <param name="cancellationToken">Ends the wait for a place in the queue. A queued change is always run.</param>
    public async ValueTask<T> WriteAsync<T>(Func<SqliteConnection, T> change, CancellationToken cancellationToken)
    {
        var write = new PendingWrite<T>(change);
        await _queue.Writer.WriteAsync(write, cancellationToken);
        return await write.Outcome;
    }

    /// <summary>Saves what is still waiting and closes the connection.</summary>
    public async ValueTask DisposeAsync()
    {
        _queue.Writer.TryComplete();
        await _loop;

        _begin.Dispose();
        _commit.Dispose();
        _rollback.Dispose();
        _beginChange.Dispose();
        _keepChange.Dispose();
        _undoChange.Dispose();
        await _connection.DisposeAsync();
    }

    private async Task RunAsync()
    {
        var step = new List<PendingWrite>(LargestStep);
        while (await _queue.Reader.WaitToReadAsync())
        {
            while (step.Count < LargestStep && _queue.Reader.TryRead(out PendingWrite? write))
            {
                step.Add(write);
            }

            Save(step);
            step.Clear();
        }
    }

    private void Save(List<PendingWrite> step)
    {
        try
        {
            _begin.ExecuteNonQuery();
            foreach (PendingWrite write in step)
            {
                RunAlone(write);
            }

            // On disk from here on.
            _commit.ExecuteNonQuery();
        }
        catch (SqliteException error)
        {
            UndoStep();
            foreach (PendingWrite write in step)
            {
                write.Abort(error);
            }

            return;
        }

        foreach (PendingWrite write in step)
        {
            write.Complete();
        }
    }

    /// <summary>Runs one change so that its failure undoes only this change.</summary>
    private void RunAlone(PendingWrite write)
    {
        _beginChange.ExecuteNonQuery();
        if (write.TryRun(_connection))
        {
            _keepChange.ExecuteNonQuery();
        }
        else
        {
            _undoChange.ExecuteNonQuery();
        }
    }

    private void UndoStep()
    {
        try
        {
            _rollback.ExecuteNonQuery();
        }
        catch (SqliteException)
        {
            // SQLite has already undone the step itself, for example when the disk is full.
        }
    }

    private SqliteCommand Prepare(string sql)
    {
        SqliteCommand command = _connection.CreateCommand();
        command.CommandText = sql;
        return command;
    }
}
