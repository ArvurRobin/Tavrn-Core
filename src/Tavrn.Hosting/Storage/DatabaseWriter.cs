using System.Runtime.ExceptionServices;
using System.Threading.Channels;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// The only place that writes to the database. Changes wait in a queue, and everything that is waiting is
/// saved to disk in one step.
/// </summary>
/// <remarks>
/// SQLite allows one writer at a time. Writing safely to disk is slow per step, not per change, so saving many
/// changes together keeps the program fast under load without giving up crash safety.
/// It has its own thread, because waiting for the disk would otherwise hold up a thread that all other work shares.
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
    private readonly Action _afterSave;
    private readonly FixedStatement _begin;
    private readonly FixedStatement _commit;
    private readonly FixedStatement _rollback;
    private readonly FixedStatement _beginChange;
    private readonly FixedStatement _keepChange;
    private readonly FixedStatement _undoChange;
    private readonly Thread _thread;

    // Wakes the writer's thread when a change arrives or the writer is closed.
    private readonly ManualResetEventSlim _wake = new();

    /// <param name="connection">The only connection that can write. The writer closes it at the end.</param>
    /// <param name="afterSave">
    /// Runs on the writer's thread each time something is safely on disk. It must be quick and must not throw.
    /// </param>
    public DatabaseWriter(SqliteConnection connection, Action afterSave)
    {
        _connection = connection;
        _afterSave = afterSave;
        _begin = new FixedStatement(connection, "BEGIN IMMEDIATE");
        _commit = new FixedStatement(connection, "COMMIT");
        _rollback = new FixedStatement(connection, "ROLLBACK");
        _beginChange = new FixedStatement(connection, "SAVEPOINT change");
        _keepChange = new FixedStatement(connection, "RELEASE change");
        _undoChange = new FixedStatement(connection, "ROLLBACK TO change");
        _thread = new Thread(Run) { IsBackground = true, Name = "Database writer" };
        _thread.Start();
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
        _wake.Set();
        return await write.Outcome;
    }

    /// <summary>Saves what is still waiting and closes the connection.</summary>
    public async ValueTask DisposeAsync()
    {
        _queue.Writer.TryComplete();
        _wake.Set();
        _thread.Join();

        // The wake signal is not disposed: a caller whose change was just saved may still be about to set it.

        _begin.Dispose();
        _commit.Dispose();
        _rollback.Dispose();
        _beginChange.Dispose();
        _keepChange.Dispose();
        _undoChange.Dispose();
        await _connection.DisposeAsync();
    }

    private void Run()
    {
        var step = new List<PendingWrite>(LargestStep);
        while (TakeWaiting(step))
        {
            Save(step);
            step.Clear();
        }
    }

    /// <summary>
    /// Fills the step with the changes that wait, and sleeps until one arrives if there are none.
    /// </summary>
    /// <returns>False once the writer is closed and nothing waits any more.</returns>
    private bool TakeWaiting(List<PendingWrite> step)
    {
        while (true)
        {
            // Reset before looking, so that a change arriving right after the look wakes the thread again.
            _wake.Reset();
            while (step.Count < LargestStep && _queue.Reader.TryRead(out PendingWrite? write))
            {
                step.Add(write);
            }

            if (step.Count > 0)
            {
                return true;
            }

            if (_queue.Reader.Completion.IsCompleted)
            {
                return false;
            }

            _wake.Wait();
        }
    }

    private void Save(List<PendingWrite> step)
    {
        try
        {
            _begin.Run();
            foreach (PendingWrite write in step)
            {
                RunAlone(write);
            }

            // On disk from here on.
            _commit.Run();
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

        _afterSave();
    }

    /// <summary>Runs one change so that its failure undoes only this change.</summary>
    private void RunAlone(PendingWrite write)
    {
        _beginChange.Run();
        if (write.TryRun(_connection))
        {
            _keepChange.Run();
        }
        else if (write.Error is SqliteException error && IsStepUndone())
        {
            // The whole step is lost, for example because the disk is full. Everyone in it gets the real reason.
            ExceptionDispatchInfo.Throw(error);
        }
        else
        {
            // Undoing keeps the savepoint itself, so it is still removed afterwards.
            _undoChange.Run();
            _keepChange.Run();
        }
    }

    /// <summary>After some errors, SQLite undoes the whole step by itself.</summary>
    private bool IsStepUndone()
    {
        const int NoTransaction = 1;
        return raw.sqlite3_get_autocommit(_connection.Handle!) == NoTransaction;
    }

    private void UndoStep()
    {
        try
        {
            _rollback.Run();
        }
        catch (SqliteException)
        {
            // SQLite has already undone the step itself, for example when the disk is full.
        }
    }
}
