using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Tavrn.Hosting.Settings;

/// <summary>Reads the settings file of a program, and creates it with default values on the first start.</summary>
public static class SettingsFile
{
    // Real settings files have a few hundred bytes. The limit only stops a wrong file from filling the memory.
    private const int LargestFileBytes = 64 * 1024;

    /// <summary>Loads the settings. Returns false if the file exists but cannot be used.</summary>
    /// <param name="path">Where the file is or will be.</param>
    /// <param name="format">How to read and write the settings. It is generated while building.</param>
    /// <param name="settings">The loaded settings, or the default values if there was no file.</param>
    /// <param name="problem">What is wrong with the file, for the person who starts the program.</param>
    public static bool TryLoadOrCreate<T>(
        string path,
        JsonTypeInfo<T> format,
        [NotNullWhen(true)] out T? settings,
        [NotNullWhen(false)] out string? problem)
        where T : class, new()
    {
        try
        {
            if (!File.Exists(path))
            {
                settings = new T();
                problem = null;
                WriteCompletely(path, JsonSerializer.SerializeToUtf8Bytes(settings, format));
                return true;
            }

            if (new FileInfo(path).Length > LargestFileBytes)
            {
                settings = null;
                problem = "The file is too large to be a settings file.";
                return false;
            }

            settings = JsonSerializer.Deserialize(File.ReadAllBytes(path), format);
            problem = settings is null ? "The file contains no settings." : null;
            return settings is not null;
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            settings = null;
            problem = error.Message;
            return false;
        }
    }

    /// <summary>
    /// Writes under another name first. A power cut then leaves either no settings file or a complete one, never
    /// an empty one that would stop every later start.
    /// </summary>
    private static void WriteCompletely(string path, byte[] content)
    {
        string unfinishedPath = path + ".new";
        using (var file = new FileStream(unfinishedPath, FileMode.Create, FileAccess.Write))
        {
            file.Write(content);
            file.Flush(flushToDisk: true);
        }

        File.Move(unfinishedPath, path);
    }
}
