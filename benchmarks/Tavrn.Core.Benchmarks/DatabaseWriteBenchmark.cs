using BenchmarkDotNet.Attributes;
using Microsoft.Data.Sqlite;
using Tavrn.Hosting.Storage;

namespace Tavrn.Core.Benchmarks;

/// <summary>
/// Shows what saving changes together is worth: 100 changes that wait at the same time should cost far less
/// than 100 times one change.
/// </summary>
[MemoryDiagnoser]
public class DatabaseWriteBenchmark
{
    private const int Together = 100;

    private static readonly SchemaChange[] s_changes =
        [new(1, "create_notes", "CREATE TABLE notes (text TEXT NOT NULL) STRICT")];

    private readonly Task<long>[] _waiting = new Task<long>[Together];
    private string _folder = "";
    private Database? _database;

    [GlobalSetup]
    public void Open()
    {
        _folder = Directory.CreateTempSubdirectory("tavrn-benchmark-").FullName;
        Database.TryOpen(Path.Combine(_folder, "tavrn.db"), s_changes, TimeProvider.System, out _database);
    }

    [GlobalCleanup]
    public async Task CloseAsync()
    {
        await _database!.DisposeAsync();
        Directory.Delete(_folder, recursive: true);
    }

    [Benchmark]
    public async Task<long> OneChangeAsync()
    {
        return await _database!.WriteAsync(Insert, CancellationToken.None);
    }

    [Benchmark(OperationsPerInvoke = Together)]
    public async Task HundredChangesAtOnceAsync()
    {
        for (int i = 0; i < Together; i++)
        {
            _waiting[i] = _database!.WriteAsync(Insert, CancellationToken.None).AsTask();
        }

        await Task.WhenAll(_waiting);
    }

    private static long Insert(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO notes (text) VALUES ('this is a normal chat message') RETURNING rowid";
        return (long)command.ExecuteScalar()!;
    }
}
