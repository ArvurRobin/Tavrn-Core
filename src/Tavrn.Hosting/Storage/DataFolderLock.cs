namespace Tavrn.Hosting.Storage;

/// <summary>
/// Makes sure that only one program works with a data folder. Replacing the database of a running program would destroy
/// it.
/// </summary>
/// <remarks>The system frees the lock when the program ends, also after a crash.</remarks>
public sealed class DataFolderLock : IDisposable
{
    private readonly FileStream _file;

    private DataFolderLock(FileStream file)
    {
        _file = file;
    }

    /// <summary>Takes the lock, or returns nothing if another program has it.</summary>
    /// <exception cref="UnauthorizedAccessException">The program may not write in the folder.</exception>
    public static DataFolderLock? TryTake(DataFolder dataFolder)
    {
        string path = Path.Combine(dataFolder.Path, "in-use.lock");
        try
        {
            var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return new DataFolderLock(file);
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Frees the lock.</summary>
    public void Dispose()
    {
        _file.Dispose();
    }
}
