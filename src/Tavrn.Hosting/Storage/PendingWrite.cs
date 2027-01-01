using Microsoft.Data.Sqlite;

namespace Tavrn.Hosting.Storage;

/// <summary>A change that waits in the writer's queue.</summary>
internal abstract class PendingWrite
{
    protected PendingWrite(long source)
    {
        Source = source;
    }

    /// <summary>For whom the change is made. All sources have their turn one after the other.</summary>
    public long Source { get; }

    /// <summary>The next change of the same source. Only the queue uses it.</summary>
    public PendingWrite? Next { get; set; }

    /// <summary>Why the change failed, or nothing if it did not.</summary>
    public Exception? Error { get; protected set; }

    /// <summary>Makes the change inside the writer's open transaction and remembers its outcome.</summary>
    /// <returns>False if the change failed and must be undone.</returns>
    public abstract bool TryRun(SqliteConnection connection);

    /// <summary>Tells the caller the outcome. Called once the change is safely on disk, or undone.</summary>
    public abstract void Complete();

    /// <summary>Tells the caller that nothing was saved, because the whole step failed.</summary>
    public abstract void Abort(Exception error);
}
