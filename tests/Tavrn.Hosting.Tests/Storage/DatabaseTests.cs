using Microsoft.Data.Sqlite;
using Tavrn.Hosting.Storage;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Storage;

public sealed class DatabaseTests : IDisposable
{
    private static readonly SchemaChange s_createNotes = new(
        1,
        "create_notes",
        "CREATE TABLE notes (text TEXT NOT NULL UNIQUE) STRICT");

    private static readonly SchemaChange s_addAuthor = new(
        2,
        "add_author",
        "ALTER TABLE notes ADD COLUMN author TEXT");

    private readonly TemporaryFolder _temporary = new();
    private readonly TestClock _clock = new();

    public void Dispose()
    {
        _temporary.Dispose();
    }

    [Fact]
    public async Task TryOpen_NewFile_AppliesAllChangesWithTheirTime()
    {
        await using Database database = Open(s_createNotes, s_addAuthor);

        Assert.Equal(2, database.SchemaVersion);
        string applied = await ReadTextAsync(
            database,
            "SELECT group_concat(number || ':' || name || ':' || applied_at) FROM schema_version");
        long now = _clock.Now.ToUnixTimeMilliseconds();
        Assert.Equal($"1:create_notes:{now},2:add_author:{now}", applied);
    }

    [Fact]
    public async Task TryOpen_ExistingFile_AppliesOnlyNewChangesAndKeepsTheData()
    {
        await using (Database first = Open(s_createNotes))
        {
            await AddNoteAsync(first, "kept");
        }

        await using Database second = Open(s_createNotes, s_addAuthor);

        Assert.Equal(2, second.SchemaVersion);
        Assert.Equal("kept", await ReadTextAsync(second, "SELECT text FROM notes WHERE author IS NULL"));
    }

    [Fact]
    public async Task TryOpen_ByAProgram_WaitsUntilChangesAreOnDisk()
    {
        const long Full = 2;
        await using Database database = Open(s_createNotes);

        long level = await database.WriteAsync(
            connection => (long)connection.ReadValue("PRAGMA synchronous")!,
            TestContext.Current.CancellationToken);

        Assert.Equal(Full, level);
    }

    [Fact]
    public async Task TryOpen_FileOfANewerProgram_IsRefusedAndLeftUntouched()
    {
        await using (Database newer = Open(s_createNotes, s_addAuthor))
        {
            await AddNoteAsync(newer, "kept");
        }

        bool isOpen = Database.TryOpen(Path, [s_createNotes], _clock, out Database? older);

        Assert.False(isOpen);
        Assert.Null(older);
        await using Database again = Open(s_createNotes, s_addAuthor);
        Assert.Equal("kept", await ReadTextAsync(again, "SELECT text FROM notes"));
    }

    [Fact]
    public async Task TryOpen_WhenAChangeFails_AppliesNothingOfIt()
    {
        var broken = new SchemaChange(2, "broken", "CREATE TABLE extra (id INTEGER); THIS IS NOT SQL;");

        Assert.Throws<SqliteException>(() => Database.TryOpen(Path, [s_createNotes, broken], _clock, out _));

        await using Database database = Open(s_createNotes);
        Assert.Equal(1, database.SchemaVersion);
        Assert.Equal("0", await ReadTextAsync(database, "SELECT COUNT(*) FROM sqlite_schema WHERE name = 'extra'"));
    }

    [Fact]
    public void TryOpen_WithAGapInTheNumbers_Fails()
    {
        Assert.Throws<InvalidOperationException>(() => Database.TryOpen(Path, [s_addAuthor], _clock, out _));
    }

    [Fact]
    public async Task ReadAsync_WhileSomethingIsSaved_SeesOneMomentOnly()
    {
        await using Database database = Open(s_createNotes, s_addAuthor);
        await AddNoteAsync(database, "first");
        const string Count = "SELECT COUNT(*) FROM notes";

        using var hasCounted = new ManualResetEventSlim();
        using var hasSaved = new ManualResetEventSlim();
        CancellationToken stop = TestContext.Current.CancellationToken;

        // On another thread, because the query waits in its middle.
        Task<(object? Before, object? After)> reading = Task.Run(
            async () => await database.ReadAsync(
                connection =>
                {
                    object? before = connection.ReadValue(Count);
                    hasCounted.Set();
                    hasSaved.Wait(stop);
                    return (before, connection.ReadValue(Count));
                },
                stop),
            stop);
        hasCounted.Wait(stop);
        await AddNoteAsync(database, "second");
        hasSaved.Set();

        Assert.Equal((1L, 1L), await reading);
        Assert.Equal("2", await ReadTextAsync(database, Count));
    }

    [Fact]
    public async Task ReadAsync_AfterAFailedQuery_StillWorks()
    {
        await using Database database = Open(s_createNotes, s_addAuthor);

        // More often than there are connections, so that each of them has failed once.
        for (int i = 0; i < 5; i++)
        {
            await Assert.ThrowsAsync<SqliteException>(
                async () => await ReadTextAsync(database, "SELECT missing FROM notes"));
        }

        Assert.Equal("0", await ReadTextAsync(database, "SELECT COUNT(*) FROM notes"));
    }

    [Fact]
    public async Task TryOpen_SetsCrashSafetyAndRealDeletion()
    {
        await using Database database = Open(s_createNotes);

        string settings = await database.WriteAsync(ReadSafetySettings, TestContext.Current.CancellationToken);

        // synchronous 2 means FULL.
        Assert.Equal("wal,2,1", settings);
    }

    [Fact]
    public async Task Write_ReturnsItsResult_AndReadersSeeIt()
    {
        await using Database database = Open(s_createNotes);

        long rowId = await AddNoteAsync(database, "hello");

        Assert.Equal(1, rowId);
        Assert.Equal("hello", await ReadTextAsync(database, "SELECT text FROM notes"));
    }

    [Fact]
    public async Task Write_ThatFails_IsUndoneAloneWhileOthersAreSaved()
    {
        await using Database database = Open(s_createNotes);
        await AddNoteAsync(database, "taken");

        // All three wait in the queue together, so they are saved in the same step.
        Task<long> before = AddNoteAsync(database, "before").AsTask();
        Task<long> failing = database.WriteAsync(
            connection =>
            {
                Insert(connection, "half done");
                return Insert(connection, "taken");
            },
            TestContext.Current.CancellationToken).AsTask();
        Task<long> after = AddNoteAsync(database, "after").AsTask();

        await Assert.ThrowsAsync<SqliteException>(() => failing);
        await before;
        await after;
        string notes = await ReadTextAsync(
            database,
            "SELECT group_concat(text) FROM (SELECT text FROM notes ORDER BY text)");
        Assert.Equal("after,before,taken", notes);
    }

    [Fact]
    public async Task Saved_ComesOnlyAfterReadersCanSeeTheChange()
    {
        await using Database database = Open(s_createNotes);
        using var saved = new SemaphoreSlim(0);
        database.Saved += () => saved.Release();

        await AddNoteAsync(database, "first");
        await saved.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal("first", await ReadTextAsync(database, "SELECT text FROM notes"));
    }

    [Fact]
    public async Task Write_FromManyCallersAtOnce_SavesEverything()
    {
        await using Database database = Open(s_createNotes);

        await Parallel.ForAsync(0, 2_000, TestContext.Current.CancellationToken, async (number, _) =>
        {
            await AddNoteAsync(database, $"note {number}");
        });

        Assert.Equal("2000", await ReadTextAsync(database, "SELECT COUNT(*) FROM notes"));
    }

    [Fact]
    public async Task Write_WhileAnotherProgramHasLockedTheDatabase_Waits()
    {
        await using Database database = Open(s_createNotes);
        using SqliteConnection other = ConnectLikeAnotherProgram();
        Scalar(other, "BEGIN IMMEDIATE");

        Task<long> waiting = AddNoteAsync(database, "patient").AsTask();
        await Task.Delay(TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken);
        Assert.False(waiting.IsCompleted);
        Scalar(other, "COMMIT");

        Assert.Equal(1, await waiting);
    }

    [Fact]
    public async Task Write_WhenTheDatabaseIsFull_FailsWithTheRealReasonAndLaterWritesWork()
    {
        const int DatabaseFull = 13;
        await using Database database = Open(s_createNotes);
        await database.WriteAsync(
            connection => Scalar(connection, "PRAGMA max_page_count = 50"),
            TestContext.Current.CancellationToken);

        SqliteException error = await Assert.ThrowsAsync<SqliteException>(
            async () => await AddNoteAsync(database, new string('x', 1_000_000)));

        Assert.Equal(DatabaseFull, error.SqliteErrorCode);
        Assert.Equal(1, await AddNoteAsync(database, "small"));
    }

    [Fact]
    public async Task Write_AfterALongRead_ShrinksTheWalFile()
    {
        const long LargestWalBytes = 5 * 1024 * 1024;
        await using Database database = Open(s_createNotes);
        using SqliteConnection other = ConnectLikeAnotherProgram();
        Scalar(other, "BEGIN");
        Scalar(other, "SELECT COUNT(*) FROM notes");
        for (int i = 0; i < 10; i++)
        {
            await AddNoteAsync(database, i + new string('x', 1_000_000));
        }

        Assert.True(new FileInfo(Path + "-wal").Length > LargestWalBytes);
        Scalar(other, "COMMIT");
        await AddNoteAsync(database, "copies the WAL file into the database");
        await AddNoteAsync(database, "starts the WAL file again");

        Assert.True(new FileInfo(Path + "-wal").Length < LargestWalBytes);
    }

    [Fact]
    public async Task Read_CannotChangeAnything()
    {
        await using Database database = Open(s_createNotes);

        await Assert.ThrowsAsync<SqliteException>(async () => await ReadTextAsync(
            database,
            "INSERT INTO notes (text) VALUES ('sneaky') RETURNING text"));
    }

    [Fact]
    public async Task Dispose_SavesWaitingWritesAndLeavesOneFile()
    {
        Database database = Open(s_createNotes);
        Task<long> waiting = AddNoteAsync(database, "last words").AsTask();

        await database.DisposeAsync();

        await waiting;
        Assert.Equal(["tavrn.db"], Directory.GetFiles(_temporary.Path).Select(System.IO.Path.GetFileName));
    }

    private string Path => _temporary.File("tavrn.db");

    private Database Open(params SchemaChange[] changes)
    {
        Assert.True(Database.TryOpen(Path, changes, _clock, out Database? database));
        return database;
    }

    private SqliteConnection ConnectLikeAnotherProgram()
    {
        var connection = new SqliteConnection($"Data Source={Path};Pooling=False");
        connection.Open();
        return connection;
    }

    private static ValueTask<long> AddNoteAsync(Database database, string text)
    {
        return database.WriteAsync(connection => Insert(connection, text), TestContext.Current.CancellationToken);
    }

    private static ValueTask<string> ReadTextAsync(Database database, string sql)
    {
        return database.ReadAsync(connection => Scalar(connection, sql), TestContext.Current.CancellationToken);
    }

    private static long Insert(SqliteConnection connection, string text)
    {
        return (long)connection.ReadValue(
            "INSERT INTO notes (text) VALUES ($text) RETURNING rowid",
            ("$text", text))!;
    }

    private static string ReadSafetySettings(SqliteConnection connection)
    {
        return string.Join(
            ',',
            Scalar(connection, "PRAGMA journal_mode"),
            Scalar(connection, "PRAGMA synchronous"),
            Scalar(connection, "PRAGMA secure_delete"));
    }

    private static string Scalar(SqliteConnection connection, string sql)
    {
        return Convert.ToString(connection.ReadValue(sql), System.Globalization.CultureInfo.InvariantCulture)!;
    }
}
