using Tavrn.Hosting.Storage;

namespace Tavrn.Testing;

/// <summary>Opens databases for tests, which do not have to survive a power cut.</summary>
public static class TestDatabase
{
    /// <summary>
    /// Opens the database like the program does, but without waiting until each change is safely on disk. On slow disks
    /// that wait takes most of the time of a test.
    /// </summary>
    /// <param name="path">The database file. It is created if it is missing.</param>
    /// <param name="changes">All schema changes, in order.</param>
    /// <exception cref="InvalidOperationException">The file has newer schema changes than these.</exception>
    public static Database Open(string path, IReadOnlyList<SchemaChange> changes)
    {
        return Database.TryOpen(path, changes, TimeProvider.System, waitsForDisk: false, out Database? database)
            ? database
            : throw new InvalidOperationException("The database has newer schema changes than the test knows.");
    }
}
