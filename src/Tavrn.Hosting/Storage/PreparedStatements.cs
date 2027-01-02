namespace Tavrn.Hosting.Storage;

/// <summary>
/// The statements that a connection has run lately, ready to run again. Understanding the text of a statement costs
/// SQLite several times as much as running it, and a program runs the same few again and again.
/// </summary>
/// <remarks>Like its connection, it must only be used by one thread at a time.</remarks>
internal sealed class PreparedStatements : IDisposable
{
    /// <summary>Each needs a few KB. More than this are only used now and then.</summary>
    public const int MostKept = 64;

    private readonly Dictionary<string, Entry> _kept = new(MostKept);
    private long _uses;

    /// <summary>
    /// Returns the kept statement and reserves it, or nothing if it has to be created. That is also the case while the
    /// same statement is still running, because a query can ask for more while it reads its rows.
    /// </summary>
    public PreparedSql? Take(string sql)
    {
        if (!_kept.TryGetValue(sql, out Entry? entry) || entry.IsTaken)
        {
            return null;
        }

        entry.IsTaken = true;
        entry.LastUse = ++_uses;
        return entry.Sql;
    }

    /// <summary>Gives a statement back, or a new one that is to be kept from now on.</summary>
    public void Return(PreparedSql sql)
    {
        if (!_kept.TryGetValue(sql.Text, out Entry? entry))
        {
            MakeRoom();
            _kept.Add(sql.Text, new Entry(sql) { LastUse = ++_uses });
        }
        else if (entry.Sql == sql)
        {
            entry.IsTaken = false;
        }
        else
        {
            // Created while the kept one was running.
            sql.Dispose();
        }
    }

    /// <summary>Forgets a statement that has failed, whatever state it is in.</summary>
    public void Drop(PreparedSql sql)
    {
        if (_kept.TryGetValue(sql.Text, out Entry? entry) && entry.Sql == sql)
        {
            _kept.Remove(sql.Text);
        }

        sql.Dispose();
    }

    public void Dispose()
    {
        foreach (Entry entry in _kept.Values)
        {
            entry.Sql.Dispose();
        }

        _kept.Clear();
    }

    /// <summary>Removes the statement that was not used for the longest time, if there is no place left.</summary>
    private void MakeRoom()
    {
        if (_kept.Count < MostKept)
        {
            return;
        }

        Entry? oldest = null;
        foreach (Entry entry in _kept.Values)
        {
            if (!entry.IsTaken && (oldest is null || entry.LastUse < oldest.LastUse))
            {
                oldest = entry;
            }
        }

        if (oldest is not null)
        {
            Drop(oldest.Sql);
        }
    }

    private sealed class Entry(PreparedSql sql)
    {
        public PreparedSql Sql { get; } = sql;

        public bool IsTaken { get; set; }

        public long LastUse { get; set; }
    }
}
