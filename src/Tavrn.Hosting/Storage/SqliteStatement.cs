using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// One statement that SQLite has understood and that can run any number of times, each time with other values.
/// </summary>
/// <remarks>
/// It belongs to one connection. Whoever created it must dispose of it before the connection is closed, and must not
/// use it from two threads at once.
/// </remarks>
internal sealed unsafe class SqliteStatement : IDisposable
{
    // Holds nearly every text without asking for memory.
    private const int ShortTextBytes = 512;

    private readonly SqliteConnection _connection;
    private readonly nint _database;
    private readonly string[] _parameters;
    private nint _statement;

    private SqliteStatement(SqliteConnection connection, nint database, nint statement)
    {
        _connection = connection;
        _database = database;
        _statement = statement;
        _parameters = ReadParameters(statement);
        ChangesData = SqliteLibrary.IsReadOnly(statement) == 0;
    }

    /// <summary>Whether it can change the database. A query cannot.</summary>
    public bool ChangesData { get; }

    /// <summary>How many rows the last run has added, changed or deleted.</summary>
    public int ChangedRows => ChangesData ? SqliteLibrary.CountChanges(_database) : 0;

    /// <summary>The current row, after <see cref="Step"/> has found one.</summary>
    public SqliteRow Row => new(_statement);

    /// <summary>Prepares the first statement of a text.</summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="sql">One or more statements.</param>
    /// <param name="isKept">Whether it will run often.</param>
    /// <param name="length">How many bytes belong to the first statement. The next one begins there.</param>
    /// <returns>The statement, or nothing if there are only spaces and comments left.</returns>
    /// <exception cref="SqliteException">It is not valid SQL.</exception>
    public static SqliteStatement? Prepare(
        SqliteConnection connection,
        ReadOnlySpan<byte> sql,
        bool isKept,
        out int length)
    {
        nint database = connection.Handle!.DangerousGetHandle();
        fixed (byte* text = sql)
        {
            int result = SqliteLibrary.Prepare(
                database,
                text,
                sql.Length,
                isKept ? SqliteLibrary.Persistent : 0,
                out nint statement,
                out byte* rest);
            SqliteException.ThrowExceptionForRC(result, connection.Handle);
            length = text is null ? 0 : (int)(rest - text);
            return statement == 0 ? null : new SqliteStatement(connection, database, statement);
        }
    }

    /// <summary>Hands over the values for the next run.</summary>
    /// <param name="values">
    /// May contain more than this statement needs, because several statements can share their values.
    /// </param>
    /// <exception cref="ArgumentException">A value is missing.</exception>
    public void SetValues(ReadOnlySpan<(string Name, SqliteValue Value)> values)
    {
        for (int i = 0; i < _parameters.Length; i++)
        {
            // SQLite counts from 1.
            SetValue(i + 1, Find(values, _parameters[i]));
        }
    }

    /// <summary>Runs until the next row.</summary>
    /// <returns>False if the statement is done.</returns>
    /// <exception cref="SqliteException">SQLite could not run it, for example because the disk is full.</exception>
    public bool Step()
    {
        int result = SqliteLibrary.Step(_statement);
        if (result == SqliteLibrary.Row)
        {
            return true;
        }

        if (result != SqliteLibrary.Done)
        {
            SqliteException.ThrowExceptionForRC(result, _connection.Handle);
        }

        return false;
    }

    /// <summary>Runs to the end, without looking at any rows.</summary>
    /// <exception cref="SqliteException">SQLite could not run it, for example because the disk is full.</exception>
    public void Run()
    {
        while (Step())
        {
        }
    }

    /// <summary>Ends the current run, so that it no longer holds the database, and forgets the values.</summary>
    public void Reset()
    {
        // Repeats the error of a run that has failed, which was already reported.
        _ = SqliteLibrary.Reset(_statement);
        if (_parameters.Length > 0)
        {
            // Nobody should find the last message or password hash in the memory of a statement that waits.
            _ = SqliteLibrary.ClearValues(_statement);
        }
    }

    public void Dispose()
    {
        if (_statement != 0)
        {
            _ = SqliteLibrary.Free(_statement);
            _statement = 0;
        }
    }

    private static string[] ReadParameters(nint statement)
    {
        int count = SqliteLibrary.CountParameters(statement);
        string[] names = count == 0 ? [] : new string[count];
        for (int i = 0; i < count; i++)
        {
            names[i] = Marshal.PtrToStringUTF8((nint)SqliteLibrary.GetParameterName(statement, i + 1)) ?? "";
        }

        return names;
    }

    private static SqliteValue Find(ReadOnlySpan<(string Name, SqliteValue Value)> values, string name)
    {
        // There are only a few, so looking at each is faster than anything clever.
        foreach ((string Name, SqliteValue Value) entry in values)
        {
            if (entry.Name == name)
            {
                return entry.Value;
            }
        }

        throw new ArgumentException($"The value {name} is missing.", nameof(values));
    }

    private void SetValue(int number, SqliteValue value)
    {
        int result;
        if (value.IsNumber)
        {
            result = SqliteLibrary.SetInteger(_statement, number, value.Number);
        }
        else if (value.Text is string text)
        {
            result = SetText(number, text);
        }
        else if (value.Bytes is byte[] bytes)
        {
            result = SetBytes(number, bytes);
        }
        else
        {
            result = SqliteLibrary.SetNull(_statement, number);
        }

        SqliteException.ThrowExceptionForRC(result, _connection.Handle);
    }

    private int SetText(int number, string text)
    {
        int most = Encoding.UTF8.GetMaxByteCount(text.Length);
        byte[]? rented = most > ShortTextBytes ? ArrayPool<byte>.Shared.Rent(most) : null;
        Span<byte> buffer = rented ?? stackalloc byte[ShortTextBytes];
        try
        {
            int length = Encoding.UTF8.GetBytes(text, buffer);
            fixed (byte* bytes = buffer)
            {
                return SqliteLibrary.SetText(_statement, number, bytes, length, SqliteLibrary.Copy);
            }
        }
        finally
        {
            if (rented is not null)
            {
                ArrayPool<byte>.Shared.Return(rented);
            }
        }
    }

    private int SetBytes(int number, byte[] value)
    {
        // Without an address, SQLite would take an empty list for nothing at all.
        byte none = 0;
        fixed (byte* bytes = value)
        {
            return SqliteLibrary.SetBlob(
                _statement,
                number,
                bytes is null ? &none : bytes,
                value.Length,
                SqliteLibrary.Copy);
        }
    }
}
