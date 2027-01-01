using Microsoft.Data.Sqlite;
using Tavrn.Hosting.Storage;
using Tavrn.Testing;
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

        _connection.Run(AddSql, ("$id", 1), ("$text", SqliteValue.Nothing));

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

    [Theory]
    [InlineData("")]
    [InlineData("Grüße 👋")]
    [InlineData("before\0after")]
    public void Text_ComesBackUnchanged(string text)
    {
        string longText = string.Concat(Enumerable.Repeat(text + "ä", 1000));

        Assert.Equal(text, _connection.ReadValue("SELECT $text", ("$text", text)));
        Assert.Equal(longText, _connection.ReadValue("SELECT $text", ("$text", longText)));
    }

    [Fact]
    public void OtherValues_ComeBackUnchanged()
    {
        byte[] bytes = [0, 1, 255];

        Assert.Equal(long.MinValue, _connection.ReadValue("SELECT $value", ("$value", long.MinValue)));
        Assert.Equal(bytes, _connection.ReadValue("SELECT $value", ("$value", bytes)));
        Assert.Equal(Array.Empty<byte>(), _connection.ReadValue("SELECT $value", ("$value", Array.Empty<byte>())));
        Assert.Null(_connection.ReadValue("SELECT $value", ("$value", SqliteValue.Nothing)));
        Assert.Equal(0.5, _connection.ReadValue("SELECT 0.5"));
    }

    [Fact]
    public void EmptyColumn_IsNeverMistakenForAValue()
    {
        const string Sql = "SELECT NULL AS missing";

        Assert.Equal([true], _connection.ReadAll(Sql, row => row.GetInt64OrNull(0) is null));
        Assert.Equal([true], _connection.ReadAll(Sql, row => row.GetStringOrNull(0) is null));
        Assert.Equal([true], _connection.ReadAll(Sql, row => row.GetBytesOrNull(0) is null));
        Assert.Throws<InvalidOperationException>(() => _connection.ReadAll(Sql, row => row.GetInt64(0)));
        Assert.Throws<InvalidOperationException>(() => _connection.ReadAll(Sql, row => row.GetString(0)));
        Assert.Throws<InvalidOperationException>(() => _connection.ReadAll(Sql, row => row.GetBytes(0)));
    }

    [Fact]
    public void Number_ThatIsTooLarge_IsNotCutOff()
    {
        const string Sql = "SELECT 5000000000";

        Assert.Throws<OverflowException>(() => _connection.ReadAll(Sql, row => row.GetInt32(0)));
        Assert.Throws<OverflowException>(() => _connection.ReadAll(Sql, row => row.GetByte(0)));
    }

    [Fact]
    public void MissingValue_IsAnError()
    {
        Assert.Throws<ArgumentException>(() => _connection.Run(AddSql, ("$id", 1)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("-- only a comment")]
    public void TextWithoutSql_ReturnsNoRows(string sql)
    {
        Assert.Equal(0, _connection.Run(sql));
        Assert.Throws<ArgumentException>(() => _connection.ReadValue(sql));
    }

    [Fact]
    public void SeveralStatements_RunInTurnAndTheLastOneAnswers()
    {
        // The second one uses a table that does not exist before the first has run.
        const string Sql = """
            CREATE TABLE more (id INTEGER) STRICT;
            INSERT INTO more VALUES ($id), ($id);
            UPDATE more SET id = id + 1;
            """;

        Assert.Equal(4, _connection.Run(Sql, ("$id", 1)));
        Assert.Equal(2L, _connection.ReadValue("DELETE FROM more WHERE id < 0; SELECT SUM(id) / 2 FROM more"));
    }

    [Fact]
    public async Task Change_WaitsForAnotherProgram()
    {
        using var folder = new TemporaryFolder();
        string source = $"Data Source={folder.File("shared.db")};Pooling=False";
        using var first = new SqliteConnection(source);
        using var second = new SqliteConnection(source);
        first.Open();
        second.Open();
        first.Run("CREATE TABLE notes (id INTEGER)");
        first.Run("BEGIN IMMEDIATE");

        Task<int> change = Task.Run(() => second.Run("INSERT INTO notes VALUES (1)"));
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(change.IsCompleted);
        first.Run("COMMIT");

        Assert.Equal(1, await change);
    }

    private static string ReadText(SqliteRow row)
    {
        return row.GetString(0);
    }
}
