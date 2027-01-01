using System.Text.Json;
using Tavrn.Hosting.Backups;
using Tavrn.Hosting.Storage;

namespace Tavrn.Hosting.Updates;

/// <summary>What updates keep in the data folder.</summary>
public sealed class UpdateFiles
{
    private readonly DataFolder _dataFolder;
    private readonly string _stateFile;
    private readonly string _databaseCopy;

    /// <param name="dataFolder">The folder of the program.</param>
    public UpdateFiles(DataFolder dataFolder)
    {
        _dataFolder = dataFolder;
        _stateFile = Path.Combine(dataFolder.Path, "update.json");
        _databaseCopy = Path.Combine(dataFolder.Path, "before-update.db");
        ReadyFile = Path.Combine(dataFolder.Path, "ready");
        ProgramFolder = Path.Combine(dataFolder.Path, "program");
    }

    /// <summary>Holds the downloaded versions.</summary>
    public string ProgramFolder { get; }

    /// <summary>Exists once the program works. Its starter waits for it.</summary>
    internal string ReadyFile { get; }

    /// <summary>Reads where an update stands.</summary>
    public UpdateState Load()
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(_stateFile), UpdateFormat.Default.UpdateState)
                ?? new UpdateState();
        }
        catch (Exception error) when (error is FileNotFoundException or JsonException)
        {
            // No update so far. A damaged file leads to the version installed by hand, which refuses a newer database.
            return new UpdateState();
        }
    }

    /// <summary>
    /// Makes the next start try another version. The database must be closed, because nothing may change after this.
    /// </summary>
    /// <exception cref="IOException">The files cannot be written. Nothing has changed then.</exception>
    public void Prepare(Version next)
    {
        DatabaseCopy.Create(_dataFolder.DatabaseFile, _databaseCopy, Pace.WithoutRest(CancellationToken.None));
        Save(Load() with { Next = next.ToString(), IsTrying = false });
    }

    /// <summary>Forgets a prepared version, because another database has taken the place of the old one.</summary>
    public void Abandon()
    {
        Save(Load() with { Next = null, IsTrying = false });
        RemoveDatabaseCopy();
    }

    internal void Save(UpdateState state)
    {
        DurableFile.Replace(_stateFile, JsonSerializer.SerializeToUtf8Bytes(state, UpdateFormat.Default.UpdateState));
    }

    /// <summary>Returns to the version before, with the database as it was.</summary>
    internal void GoBack(UpdateState state)
    {
        // After a power cut in the middle, the copy may already be back in its place.
        if (File.Exists(_databaseCopy))
        {
            File.Delete(_dataFolder.DatabaseFile + "-wal");
            File.Delete(_dataFolder.DatabaseFile + "-shm");
            File.Move(_databaseCopy, _dataFolder.DatabaseFile, overwrite: true);
        }

        Save(state with { Next = null, IsTrying = false, Failed = state.Next });
    }

    /// <summary>Keeps the new version. From now on, there is no way back.</summary>
    internal void Keep(UpdateState state)
    {
        Save(new UpdateState { Current = state.Next });
        RemoveDatabaseCopy();
    }

    internal void RemoveDatabaseCopy()
    {
        File.Delete(_databaseCopy);
    }
}
