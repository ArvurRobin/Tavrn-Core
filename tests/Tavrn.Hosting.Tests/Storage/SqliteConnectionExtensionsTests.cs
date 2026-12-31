using Microsoft.Data.Sqlite;
using Tavrn.Hosting.Storage;
using Xunit;

namespace Tavrn.Hosting.Tests.Storage;

public sealed class SqliteConnectionExtensionsTests : IDisposable
{
    private const string AddSql = "INSERT INTO notes (id, text) VALUES ($id, $text)";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public SqliteConnectionExtensionsTests()
    {
        _connection.Open();
        _connection.Run("CREATE TABLE notes (id INTEGER PRIMARY KEY, text TEXT) STRICT");
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    [Fact]
    public void Run_ReturnsHowManyRowsChanged()
    {
        Assert.Equal(1, _connection.Run(AddSql, ("$id", 1), ("$text", "one")));
        Assert.Equal(1, _connection.Run(AddSql, ("$id", 2), ("$text", "two")));

        Assert.Equal(2, _connection.Run("UPDATE notes SET text = $text", ("$text", "same")));
        Assert.Equal(0, _connection.Run("DELETE FROM notes WHERE id = $id", ("$id", 3)));
    }

    [Fact]
    public void Value_CanNeverBecomeSql()
    {
        const string Entered = "'); DELETE FROM notes; --";

        _connection.Run(AddSql, ("$id", 1), ("$text", Entered));

        Assert.Equal(Entered, _connection.ReadValue("SELECT text FROM notes"));
    }

    [Fact]
    public void ReadValue_WithoutARowOrWithAnEmptyValue_ReturnsNothing()
    {
        Assert.Null(_connection.ReadValue("SELECT text FROM notes"));

        _connection.Run(AddSql, ("$id", 1), ("$text", null));

        Assert.Null(_connection.ReadValue("SELECT text FROM notes"));
        Assert.Equal(1L, _connection.ReadValue("SELECT COUNT(*) FROM notes WHERE text IS NULL"));
    }

    [Fact]
    public void ReadAnswer_TellsYesFromNo()
    {
        const string Sql = "SELECT EXISTS (SELECT 1 FROM notes WHERE id = $id)";
        _connection.Run(AddSql, ("$id", 1), ("$text", "one"));

        Assert.True(_connection.ReadAnswer(Sql, ("$id", 1)));
        Assert.False(_connection.ReadAnswer(Sql, ("$id", 2)));
    }

    [Fact]
    public void ReadFirstAndReadAll_TurnRowsIntoObjects()
    {
        const string Sql = "SELECT text FROM notes WHERE id >= $id ORDER BY id";
        _connection.Run(AddSql, ("$id", 1), ("$text", "one"));
        _connection.Run(AddSql, ("$id", 2), ("$text", "two"));

        Assert.Equal("one", _connection.ReadFirst(Sql, ReadText, ("$id", 1)));
        Assert.Null(_connection.ReadFirst(Sql, ReadText, ("$id", 3)));
        Assert.Equal(["one", "two"], _connection.ReadAll(Sql, ReadText, ("$id", 1)));
        Assert.Empty(_connection.ReadAll(Sql, ReadText, ("$id", 3)));
    }

    private static string ReadText(SqliteDataReader reader)
    {
        return reader.GetString(0);
    }
}
