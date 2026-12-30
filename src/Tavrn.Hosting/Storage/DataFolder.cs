namespace Tavrn.Hosting.Storage;

/// <summary>
/// The one folder that holds everything a program stores. Moving a Server means moving this folder.
/// </summary>
public sealed class DataFolder
{
    // On Linux, other accounts on the machine get no access at all.
    // On Windows, access rights work differently and are set when the program is installed.
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private DataFolder(string path)
    {
        Path = path;
    }

    /// <summary>The full path of the folder.</summary>
    public string Path { get; }

    /// <summary>Holds only what is needed before the database opens.</summary>
    public string SettingsFile => System.IO.Path.Combine(Path, "settings.json");

    /// <summary>Holds everything the program stores, except uploaded files.</summary>
    public string DatabaseFile => System.IO.Path.Combine(Path, "tavrn.db");

    /// <summary>Holds the files of the technical log.</summary>
    public string LogFolder => System.IO.Path.Combine(Path, "logs");

    /// <summary>Returns where a program keeps its data when the person starting it names no folder.</summary>
    /// <param name="programName">Lower case with hyphens, for example "tavrn-server".</param>
    public static string DefaultPath(string programName)
    {
        if (OperatingSystem.IsWindows())
        {
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            return System.IO.Path.Combine(programData, "Tavrn", programName);
        }

        return System.IO.Path.Combine("/var/lib", programName);
    }

    /// <summary>Creates the folder if it is missing.</summary>
    /// <exception cref="IOException">The folder cannot be created.</exception>
    /// <exception cref="UnauthorizedAccessException">The program has no right to create the folder.</exception>
    public static DataFolder Open(string path)
    {
        string fullPath = System.IO.Path.GetFullPath(path);
        CreateFolder(fullPath);

        var dataFolder = new DataFolder(fullPath);
        CreateFolder(dataFolder.LogFolder);
        return dataFolder;
    }

    private static void CreateFolder(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path);
        }
        else
        {
            Directory.CreateDirectory(path, OwnerOnly);
        }
    }
}
