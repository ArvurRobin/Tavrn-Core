using Microsoft.Data.Sqlite;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// Runs SQL with one call. Values are always handed over separately, never as part of the text, so nothing that a
/// person has entered can become SQL.
/// </summary>
/// <remarks>Each value is named the way it is in the SQL, for example <c>("$name", name)</c>.</remarks>
public static class SqliteConnectionExtensions
{
    /// <summary>Runs one or more statements without a result.</summary>
    /// <returns>How many rows were added, changed or deleted.</returns>
    public static int Run(
        this SqliteConnection connection,
        string sql,
        params ReadOnlySpan<(string Name, object? Value)> values)
    {
        using SqliteCommand command = Prepare(connection, sql, values);
        return command.ExecuteNonQuery();
    }

    /// <summary>Returns the first value of the first row, or nothing if there is none.</summary>
    public static object? ReadValue(
        this SqliteConnection connection,
        string sql,
        params ReadOnlySpan<(string Name, object? Value)> values)
    {
        using SqliteCommand command = Prepare(connection, sql, values);
        object? value = command.ExecuteScalar();
        return value is DBNull ? null : value;
    }

    /// <summary>Answers a question whose SQL returns 1 for yes and 0 for no.</summary>
    public static bool ReadAnswer(
        this SqliteConnection connection,
        string sql,
        params ReadOnlySpan<(string Name, object? Value)> values)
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
        Func<SqliteDataReader, T> read,
        params ReadOnlySpan<(string Name, object? Value)> values)
        where T : class
    {
        using SqliteCommand command = Prepare(connection, sql, values);
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read() ? read(reader) : null;
    }

    /// <summary>Returns all rows. The query must make sure that there are not too many.</summary>
    /// <param name="connection">Any connection.</param>
    /// <param name="sql">A query.</param>
    /// <param name="read">Turns the current row into an object.</param>
    /// <param name="values">The values of the query.</param>
    public static List<T> ReadAll<T>(
        this SqliteConnection connection,
        string sql,
        Func<SqliteDataReader, T> read,
        params ReadOnlySpan<(string Name, object? Value)> values)
    {
        using SqliteCommand command = Prepare(connection, sql, values);
        using SqliteDataReader reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    private static SqliteCommand Prepare(
        SqliteConnection connection,
        string sql,
        ReadOnlySpan<(string Name, object? Value)> values)
    {
        SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        foreach ((string name, object? value) in values)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}
