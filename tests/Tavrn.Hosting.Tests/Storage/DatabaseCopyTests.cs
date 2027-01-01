using Microsoft.Data.Sqlite;
using Tavrn.Hosting.Backups;
using Tavrn.Hosting.Storage;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Storage;

public sealed class DatabaseCopyTests : IDisposable
{
    private static readonly Pace s_fast = Pace.WithoutRest(CancellationToken.None);

    private readonly TemporaryFolder _folder = new();

    [Fact]
    public async Task Create_WhileTheProgramWrites_ShowsOneMoment()
    {
        string copy = _folder.File("copy.db");
        await using (Database database = OpenDatabase())
        {
            await database.WriteAsync(
                connection => connection.Run("CREATE TABLE numbers (n INTEGER)"),
                CancellationToken.None);
            using var copied = new CancellationTokenSource();
            Task<int> writing = WriteUntilAsync(database, copied.Token);

            DatabaseCopy.Create(_folder.File("tavrn.db"), copy, s_fast);
            await copied.CancelAsync();
            Assert.True(await writing > 0);
        }

        Assert.True(DatabaseCopy.IsIntact(copy, s_fast));
        using SqliteConnection connection = Open(copy);

        // Each change writes two rows, so an odd number would show half a change.
        Assert.Equal(0L, connection.ReadValue("SELECT COUNT(*) % 2 FROM numbers"));
        Assert.False(File.Exists(copy + "-wal"));
    }

    [Fact]
    public void IsIntact_OfADamagedFile_IsFalse()
    {
        string path = _folder.File("damaged.db");
        File.WriteAllText(path, new string('x', 10_000));

        Assert.False(DatabaseCopy.IsIntact(path, s_fast));
    }

    [Fact]
    public async Task Create_WhenCancelled_Stops()
    {
        await using Database database = OpenDatabase();

        Assert.Throws<OperationCanceledException>(() => DatabaseCopy.Create(
            _folder.File("tavrn.db"),
            _folder.File("copy.db"),
            Pace.WithoutRest(new CancellationToken(canceled: true))));
    }

    public void Dispose()
    {
        _folder.Dispose();
    }

    private static async Task<int> WriteUntilAsync(Database database, CancellationToken end)
    {
        int changes = 0;
        do
        {
            await database.WriteAsync(
                connection => connection.Run("INSERT INTO numbers VALUES (1), (2)"),
                CancellationToken.None);
            changes++;
        }
        while (!end.IsCancellationRequested);

        return changes;
    }

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False");
        connection.Open();
        return connection;
    }

    private Database OpenDatabase()
    {
        return TestDatabase.Open(_folder.File("tavrn.db"), []);
    }
}
