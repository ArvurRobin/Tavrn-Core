using System.Runtime.InteropServices;

namespace Tavrn.Hosting.Storage;

/// <summary>
/// The few functions of SQLite that run for every statement and every value, called without a detour.
/// </summary>
/// <remarks>
/// The usual library protects each of these calls separately against a connection that is closed at the same moment,
/// and creates an object for each value. Here, <see cref="SqliteStatement"/> takes care of that once per statement.
/// All other things, such as opening a database, still go through the usual library. The functions are described at
/// https://sqlite.org/c3ref/funclist.html.
/// </remarks>
internal static unsafe partial class SqliteLibrary
{
    public const int Ok = 0;
    public const int Row = 100;
    public const int Done = 101;

    public const int Integer = 1;
    public const int Float = 2;
    public const int Text = 3;
    public const int Blob = 4;

    /// <summary>Tells SQLite that the statement is kept and run often.</summary>
    public const uint Persistent = 1;

    /// <summary>Makes SQLite copy a value right away, because it does not stay where it is.</summary>
    public const nint Copy = -1;

    private const string Name = "e_sqlite3";

    [LibraryImport(Name, EntryPoint = "sqlite3_prepare_v3")]
    public static partial int Prepare(
        nint database,
        byte* sql,
        int sqlBytes,
        uint flags,
        out nint statement,
        out byte* rest);

    [LibraryImport(Name, EntryPoint = "sqlite3_step")]
    public static partial int Step(nint statement);

    [LibraryImport(Name, EntryPoint = "sqlite3_reset")]
    public static partial int Reset(nint statement);

    [LibraryImport(Name, EntryPoint = "sqlite3_finalize")]
    public static partial int Free(nint statement);

    [LibraryImport(Name, EntryPoint = "sqlite3_clear_bindings")]
    public static partial int ClearValues(nint statement);

    [LibraryImport(Name, EntryPoint = "sqlite3_changes")]
    public static partial int CountChanges(nint database);

    [LibraryImport(Name, EntryPoint = "sqlite3_stmt_readonly")]
    public static partial int IsReadOnly(nint statement);

    [LibraryImport(Name, EntryPoint = "sqlite3_bind_parameter_count")]
    public static partial int CountParameters(nint statement);

    [LibraryImport(Name, EntryPoint = "sqlite3_bind_parameter_name")]
    public static partial byte* GetParameterName(nint statement, int number);

    [LibraryImport(Name, EntryPoint = "sqlite3_bind_int64")]
    public static partial int SetInteger(nint statement, int number, long value);

    [LibraryImport(Name, EntryPoint = "sqlite3_bind_null")]
    public static partial int SetNull(nint statement, int number);

    [LibraryImport(Name, EntryPoint = "sqlite3_bind_text")]
    public static partial int SetText(nint statement, int number, byte* text, int bytes, nint lifetime);

    [LibraryImport(Name, EntryPoint = "sqlite3_bind_blob")]
    public static partial int SetBlob(nint statement, int number, byte* value, int bytes, nint lifetime);

    [LibraryImport(Name, EntryPoint = "sqlite3_column_count")]
    public static partial int CountColumns(nint statement);

    [LibraryImport(Name, EntryPoint = "sqlite3_column_name")]
    public static partial byte* GetColumnName(nint statement, int column);

    // The next three only read a field of the current row. Skipping what .NET does around calls that may take long
    // makes them several times faster.
    [LibraryImport(Name, EntryPoint = "sqlite3_column_type")]
    [SuppressGCTransition]
    public static partial int GetColumnType(nint statement, int column);

    [LibraryImport(Name, EntryPoint = "sqlite3_column_int64")]
    [SuppressGCTransition]
    public static partial long GetInteger(nint statement, int column);

    [LibraryImport(Name, EntryPoint = "sqlite3_column_bytes")]
    [SuppressGCTransition]
    public static partial int CountBytes(nint statement, int column);

    [LibraryImport(Name, EntryPoint = "sqlite3_column_double")]
    public static partial double GetFloat(nint statement, int column);

    [LibraryImport(Name, EntryPoint = "sqlite3_column_text")]
    public static partial byte* GetText(nint statement, int column);

    [LibraryImport(Name, EntryPoint = "sqlite3_column_blob")]
    public static partial byte* GetBlob(nint statement, int column);
}
