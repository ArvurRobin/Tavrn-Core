using System.Runtime.InteropServices;
using System.Text;

namespace Tavrn.Hosting.Storage;

/// <summary>The current row of a query. It is only valid until the query moves on to the next one.</summary>
/// <remarks>Columns are counted from 0.</remarks>
public readonly unsafe struct SqliteRow
{
    private readonly nint _statement;

    internal SqliteRow(nint statement)
    {
        _statement = statement;
    }

    /// <summary>How many columns the query returns.</summary>
    public int ColumnCount => SqliteLibrary.CountColumns(_statement);

    /// <summary>Returns the name that a column has in the query.</summary>
    public string GetName(int column)
    {
        return Marshal.PtrToStringUTF8((nint)SqliteLibrary.GetColumnName(_statement, column)) ?? "";
    }

    /// <summary>Returns a whole number.</summary>
    /// <exception cref="InvalidOperationException">The column is empty.</exception>
    public long GetInt64(int column)
    {
        // An empty column would look like a 0, which hides mistakes.
        return GetInt64OrNull(column) ?? throw CreateEmptyError(column);
    }

    /// <summary>Returns a whole number, or nothing if the column is empty.</summary>
    public long? GetInt64OrNull(int column)
    {
        return IsEmpty(column) ? null : SqliteLibrary.GetInteger(_statement, column);
    }

    /// <summary>Returns a whole number that is known to be small.</summary>
    /// <exception cref="OverflowException">It is too large.</exception>
    public int GetInt32(int column)
    {
        return checked((int)GetInt64(column));
    }

    /// <summary>Returns a whole number that is known to be very small.</summary>
    /// <exception cref="OverflowException">It is too large.</exception>
    public byte GetByte(int column)
    {
        return checked((byte)GetInt64(column));
    }

    /// <summary>Returns yes or no, which SQLite stores as 1 and 0.</summary>
    public bool GetBoolean(int column)
    {
        return GetInt64(column) != 0;
    }

    /// <summary>Returns a text.</summary>
    /// <exception cref="InvalidOperationException">The column is empty.</exception>
    public string GetString(int column)
    {
        return GetStringOrNull(column) ?? throw CreateEmptyError(column);
    }

    /// <summary>Returns a text, or nothing if the column is empty.</summary>
    public string? GetStringOrNull(int column)
    {
        // The order matters: asking for the text can change its length.
        byte* text = SqliteLibrary.GetText(_statement, column);
        return text is null
            ? null
            : Encoding.UTF8.GetString(text, SqliteLibrary.CountBytes(_statement, column));
    }

    /// <summary>Returns bytes.</summary>
    /// <exception cref="InvalidOperationException">The column is empty.</exception>
    public byte[] GetBytes(int column)
    {
        return GetBytesOrNull(column) ?? throw CreateEmptyError(column);
    }

    /// <summary>Returns bytes, or nothing if the column is empty.</summary>
    public byte[]? GetBytesOrNull(int column)
    {
        if (IsEmpty(column))
        {
            return null;
        }

        byte* bytes = SqliteLibrary.GetBlob(_statement, column);
        return new ReadOnlySpan<byte>(bytes, SqliteLibrary.CountBytes(_statement, column)).ToArray();
    }

    /// <summary>
    /// Returns whatever the column contains: a long, a double, a string, bytes or nothing. This creates an object, so
    /// it is only meant for columns whose kind is not known.
    /// </summary>
    public object? GetValue(int column)
    {
        return SqliteLibrary.GetColumnType(_statement, column) switch
        {
            SqliteLibrary.Integer => SqliteLibrary.GetInteger(_statement, column),
            SqliteLibrary.Float => SqliteLibrary.GetFloat(_statement, column),
            SqliteLibrary.Text => GetString(column),
            SqliteLibrary.Blob => GetBytes(column),
            _ => null,
        };
    }

    private bool IsEmpty(int column)
    {
        const int Null = 5;
        return SqliteLibrary.GetColumnType(_statement, column) == Null;
    }

    private InvalidOperationException CreateEmptyError(int column)
    {
        return new InvalidOperationException($"The column '{GetName(column)}' is empty.");
    }
}
