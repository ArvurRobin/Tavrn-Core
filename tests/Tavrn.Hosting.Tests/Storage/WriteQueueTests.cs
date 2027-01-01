using Microsoft.Data.Sqlite;
using Tavrn.Hosting.Storage;
using Xunit;

namespace Tavrn.Hosting.Tests.Storage;

public sealed class WriteQueueTests
{
    private readonly WriteQueue _queue = new();

    [Fact]
    public void Take_WithABusySource_GivesEachSourceItsTurn()
    {
        Add(source: 1, "busy 1", "busy 2", "busy 3");
        Add(source: 2, "calm 1", "calm 2");
        Add(source: 3, "other 1");

        Assert.Equal(["busy 1", "calm 1", "other 1", "busy 2", "calm 2", "busy 3"], TakeAll());
    }

    [Fact]
    public void Take_AfterASourceWasEmpty_StartsItAgain()
    {
        Add(source: 1, "first");
        Assert.Equal(["first"], TakeAll());

        Add(source: 1, "second", "third");

        Assert.Equal(["second", "third"], TakeAll());
    }

    [Fact]
    public void Close_RefusesNewOnesAndKeepsTheWaiting()
    {
        Add(source: 1, "waiting");

        _queue.Close();

        Assert.True(_queue.IsClosed);
        Assert.False(_queue.TryAdd(new NamedWrite(1, "late")));
        Assert.Equal(["waiting"], TakeAll());
    }

    private void Add(long source, params string[] names)
    {
        foreach (string name in names)
        {
            Assert.True(_queue.TryAdd(new NamedWrite(source, name)));
        }
    }

    private List<string> TakeAll()
    {
        var names = new List<string>();
        while (_queue.TryTake(out PendingWrite? write))
        {
            names.Add(((NamedWrite)write).Name);
        }

        return names;
    }

    private sealed class NamedWrite : PendingWrite
    {
        public NamedWrite(long source, string name)
            : base(source)
        {
            Name = name;
        }

        public string Name { get; }

        public override bool TryRun(SqliteConnection connection)
        {
            return true;
        }

        public override void Complete()
        {
            // Nobody waits for it.
        }

        public override void Abort(Exception error)
        {
            // Nobody waits for it.
        }
    }
}
