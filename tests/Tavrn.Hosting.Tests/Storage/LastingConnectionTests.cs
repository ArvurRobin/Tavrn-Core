using Microsoft.Data.Sqlite;
using Tavrn.Hosting.Storage;
using Xunit;

namespace Tavrn.Hosting.Tests.Storage;

/// <summary>Statements that are kept must behave exactly as if each had been created anew.</summary>
public sealed class LastingConnectionTests : IDisposable
{
    private const string AddSql = "INSERT INTO notes (id, text) VALUES ($id, $text)";
    private const string ListSql = "SELECT id FROM notes WHERE id >= $first ORDER BY id";

    private readonly LastingConnection _connection = new("Data Source=:memory:");

    public LastingConnectionTests()
    {
        _connection.Open();
        _connection.Run("CREATE TABLE notes (id INTEGER PRIMARY KEY, text TEXT) STRICT");
        _connection.StartKeepingStatements();
        for (int i = 1; i <= 3; i++)
        {
            _connection.Run(AddSql, ("$id", i), ("$text", $"note {i}"));
        }
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    [Fact]
    public void Statement_ThatRunsAgain_UsesTheNewValues()
    {
        Assert.Equal([1, 2, 3], ListFrom(1));
        Assert.Equal([3], ListFrom(3));
        Assert.Empty(ListFrom(4));
        Assert.Equal([2, 3], ListFrom(2));
    }

    [Fact]
    public void Statement_ThatRunsAgain_SeesAChangedTable()
    {
        const string Sql = "SELECT * FROM notes WHERE id = 1";
        Assert.Equal(2, _connection.ReadAll(Sql, row => row.ColumnCount)[0]);

        _connection.Run("ALTER TABLE notes ADD COLUMN color TEXT");

        Assert.Equal(3, _connection.ReadAll(Sql, row => row.ColumnCount)[0]);
    }

    [Fact]
    public void Statement_CanRunWhileItIsStillReading()
    {
        List<List<long>> lists = _connection.ReadAll(ListSql, row => ListFrom(row.GetInt64(0)), ("$first", 1));

        Assert.Equal([[1, 2, 3], [2, 3], [3]], lists);
        Assert.Equal([1, 2, 3], ListFrom(1));
    }

    [Fact]
    public void ReadFirst_DoesNotHoldTheDatabase()
    {
        Assert.NotNull(_connection.ReadFirst(ListSql, row => new object(), ("$first", 1)));

        // SQLite refuses this while a statement still reads the table.
        _connection.Run("DROP TABLE notes");
    }

    [Fact]
    public void Statement_ThatHasFailed_WorksTheNextTime()
    {
        Assert.Throws<SqliteException>(() => _connection.Run(AddSql, ("$id", 1), ("$text", "taken")));

        Assert.Equal(1, _connection.Run(AddSql, ("$id", 4), ("$text", "free")));
    }

    [Fact]
    public void ReadingCode_ThatFails_DoesNotSpoilTheStatement()
    {
        Assert.Throws<FormatException>(
            () => _connection.ReadAll<long>(ListSql, _ => throw new FormatException(), ("$first", 1)));

        Assert.Equal([1, 2, 3], ListFrom(1));
    }

    [Fact]
    public void ManyDifferentStatements_AllWork()
    {
        for (int round = 0; round < 2; round++)
        {
            for (int i = 0; i < 2 * PreparedStatements.MostKept; i++)
            {
                Assert.Equal((long)i, _connection.ReadValue($"SELECT {i}"));
            }
        }
    }

    private List<long> ListFrom(long first)
    {
        return _connection.ReadAll(ListSql, row => row.GetInt64(0), ("$first", first));
    }
}
