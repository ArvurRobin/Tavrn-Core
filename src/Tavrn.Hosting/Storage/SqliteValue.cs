namespace Tavrn.Hosting.Storage;

/// <summary>
/// A value for a statement: a whole number, a text, some bytes or nothing. Numbers need no object of their own.
/// </summary>
public readonly struct SqliteValue
{
    private SqliteValue(long number)
    {
        Number = number;
        IsNumber = true;
    }

    private SqliteValue(string? text)
    {
        Text = text;
    }

    private SqliteValue(byte[]? bytes)
    {
        Bytes = bytes;
    }

    /// <summary>Stands for no value, which is NULL in SQL.</summary>
    public static SqliteValue Nothing => default;

    internal bool IsNumber { get; }

    internal long Number { get; }

    internal string? Text { get; }

    internal byte[]? Bytes { get; }

    /// <summary>Takes a whole number, or nothing.</summary>
    public static implicit operator SqliteValue(long? number)
    {
        return number is long value ? new SqliteValue(value) : Nothing;
    }

    /// <summary>Takes a text, or nothing.</summary>
    public static implicit operator SqliteValue(string? text)
    {
        return new SqliteValue(text);
    }

    /// <summary>Takes bytes, or nothing.</summary>
    public static implicit operator SqliteValue(byte[]? bytes)
    {
        return new SqliteValue(bytes);
    }
}
