using System.Diagnostics.CodeAnalysis;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// The changes that wait to be saved. They are taken from each source in turn, so a source that sends very many does
/// not hold up the others. Changes of the same source keep their order.
/// </summary>
/// <remarks>
/// It has no highest length, because that would not save memory: each caller waits for the result of its change, so a
/// change that had to wait for a place would only wait somewhere else.
/// </remarks>
internal sealed class WriteQueue
{
    private readonly Lock _lock = new();

    // The first waiting change of each source, in the order in which the sources have their turn. The later ones hang
    // on the one before them, so that nothing has to be created per source.
    private readonly Queue<PendingWrite> _turns = new();
    private readonly Dictionary<long, PendingWrite> _lastOfSource = [];
    private bool _isClosed;

    /// <summary>Whether nothing can be added any more.</summary>
    public bool IsClosed
    {
        get
        {
            lock (_lock)
            {
                return _isClosed;
            }
        }
    }

    /// <summary>Adds a change behind the others of its source.</summary>
    /// <returns>False if the queue is closed.</returns>
    public bool TryAdd(PendingWrite write)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return false;
            }

            if (_lastOfSource.TryGetValue(write.Source, out PendingWrite? last))
            {
                last.Next = write;
            }
            else
            {
                _turns.Enqueue(write);
            }

            _lastOfSource[write.Source] = write;
            return true;
        }
    }

    /// <summary>Takes one change of the source whose turn it is, and puts the source behind all others.</summary>
    /// <returns>False if nothing waits.</returns>
    public bool TryTake([NotNullWhen(true)] out PendingWrite? write)
    {
        lock (_lock)
        {
            if (!_turns.TryDequeue(out write))
            {
                return false;
            }

            if (write.Next is PendingWrite next)
            {
                _turns.Enqueue(next);
                write.Next = null;
            }
            else
            {
                _lastOfSource.Remove(write.Source);
            }

            return true;
        }
    }

    /// <summary>Accepts nothing more. What already waits can still be taken.</summary>
    public void Close()
    {
        lock (_lock)
        {
            _isClosed = true;
        }
    }
}
