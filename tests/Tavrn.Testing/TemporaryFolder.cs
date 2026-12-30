namespace Tavrn.Testing;

/// <summary>An empty folder that is deleted when the test ends.</summary>
public sealed class TemporaryFolder : IDisposable
{
    /// <summary>Creates the folder in the system's place for temporary files.</summary>
    public TemporaryFolder()
    {
        Path = Directory.CreateTempSubdirectory("tavrn-test-").FullName;
    }

    /// <summary>The full path of the folder.</summary>
    public string Path { get; }

    /// <summary>Returns the path of a file in the folder. The file itself is not created.</summary>
    public string File(string name)
    {
        return System.IO.Path.Combine(Path, name);
    }

    /// <summary>Deletes the folder with everything in it.</summary>
    public void Dispose()
    {
        Directory.Delete(Path, recursive: true);
    }
}
