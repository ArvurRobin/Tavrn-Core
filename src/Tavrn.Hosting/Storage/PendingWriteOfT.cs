using Microsoft.Data.Sqlite;

namespace Tavrn.Hosting.Storage;

/// <summary>A waiting change together with the place its caller waits for the result.</summary>
internal sealed class PendingWrite<T> : PendingWrite
{
    private readonly Func<SqliteConnection, T> _change;

    // Without this option, the caller's code would continue on the writer's own thread and hold it up.
    private readonly TaskCompletionSource<T> _outcome = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private T? _result;

    public PendingWrite(long source, Func<SqliteConnection, T> change)
        : base(source)
    {
        _change = change;
    }

    public Task<T> Outcome => _outcome.Task;

    public override bool TryRun(SqliteConnection connection)
    {
        try
        {
            _result = _change(connection);
            return true;
        }
        catch (Exception error)
        {
            // Whatever goes wrong inside one change must not stop the changes of others.
            Error = error;
            return false;
        }
    }

    public override void Complete()
    {
        if (Error is null)
        {
            _outcome.SetResult(_result!);
        }
        else
        {
            _outcome.SetException(Error);
        }
    }

    public override void Abort(Exception error)
    {
        _outcome.SetException(error);
    }
}
