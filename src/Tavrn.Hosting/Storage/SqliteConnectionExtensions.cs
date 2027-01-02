using Microsoft.Data.Sqlite;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// Runs SQL with one call. Values are always handed over separately, never as part of the text, so nothing that a
/// person has entered can become SQL.
/// </summary>
/// <remarks>
/// Each value is named the way it is in the SQL, for example <c>("$name", name)</c>. A connection of the
/// <see cref="Database"/> keeps its statements ready for the next time.
/// </remarks>
public static class SqliteConnectionExtensions
{
    /// <summary>Runs one or more statements without a result.</summary>
    /// <returns>How many rows were added, changed or deleted.</returns>
    public static int Run(
        this SqliteConnection connection,
        string sql,
        params ReadOnlySpan<(string Name, SqliteValue Value)> values)
    {
        using var run = new StatementRun(connection, sql);
        int rows = 0;
        for (int i = 0; run.Sql.Find(i) is SqliteStatement statement; i++)
        {
            statement.SetValues(values);
            statement.Run();
            rows += statement.ChangedRows;
        }

        run.Succeed();
        return rows;
    }

    /// <summary>Returns the first value of the first row, or nothing if there is none.</summary>
    public static object? ReadValue(
        this SqliteConnection connection,
        string sql,
        params ReadOnlySpan<(string Name, SqliteValue Value)> values)
    {
        using var run = new StatementRun(connection, sql);
        SqliteStatement statement = run.Start(values);
        object? value = statement.Step() ? statement.Row.GetValue(0) : null;
        run.Succeed();
        return value;
    }

    /// <summary>Answers a question whose SQL returns 1 for yes and 0 for no.</summary>
    public static bool ReadAnswer(
        this SqliteConnection connection,
        string sql,
        params ReadOnlySpan<(string Name, SqliteValue Value)> values)
    {
        return ReadValue(connection, sql, values) is 1L;
    }

    /// <summary>Returns the first row, or nothing if there is none.</summary>
    /// <param name="connection">Any connection.</param>
    /// <param name="sql">A query.</param>
    /// <param name="read">Turns the current row into an object.</param>
    /// <param name="values">The values of the query.</param>
    public static T? ReadFirst<T>(
        this SqliteConnection connection,
        string sql,
        Func<SqliteRow, T> read,
        params ReadOnlySpan<(string Name, SqliteValue Value)> values)
        where T : class
    {
        using var run = new StatementRun(connection, sql);
        SqliteStatement statement = run.Start(values);
        T? row = statement.Step() ? read(statement.Row) : null;
        run.Succeed();
        return row;
    }

    /// <summary>Returns all rows. The query must make sure that there are not too many.</summary>
    /// <param name="connection">Any connection.</param>
    /// <param name="sql">A query.</param>
    /// <param name="read">Turns the current row into an object.</param>
    /// <param name="values">The values of the query.</param>
    public static List<T> ReadAll<T>(
        this SqliteConnection connection,
        string sql,
        Func<SqliteRow, T> read,
        params ReadOnlySpan<(string Name, SqliteValue Value)> values)
    {
        using var run = new StatementRun(connection, sql);
        SqliteStatement statement = run.Start(values);
        var rows = new List<T>();
        while (statement.Step())
        {
            rows.Add(read(statement.Row));
        }

        run.Succeed();
        return rows;
    }
}
