using System.Globalization;
using System.Reflection;

namespace Tavrn.Hosting.Storage;

/// <summary>Finds the schema changes that are built into a program.</summary>
public static class SchemaChanges
{
    private const string FileExtension = ".sql";
    private const int NumberLength = 4;

    /// <summary>
    /// Reads all files named like "0001_create_accounts.sql" that the program contains, in the order of their
    /// numbers.
    /// </summary>
    /// <exception cref="InvalidOperationException">A file name has no number, or the numbers have a gap.</exception>
    public static IReadOnlyList<SchemaChange> FromAssembly(Assembly assembly)
    {
        var changes = new List<SchemaChange>();
        foreach (string fileName in assembly.GetManifestResourceNames())
        {
            if (fileName.EndsWith(FileExtension, StringComparison.Ordinal))
            {
                changes.Add(Read(assembly, fileName));
            }
        }

        changes.Sort((first, second) => first.Number.CompareTo(second.Number));
        CheckNumbers(changes);
        return changes;
    }

    /// <summary>Makes sure the numbers are 1, 2, 3 and so on.</summary>
    /// <exception cref="InvalidOperationException">A number is missing or used twice.</exception>
    internal static void CheckNumbers(IReadOnlyList<SchemaChange> changes)
    {
        for (int i = 0; i < changes.Count; i++)
        {
            if (changes[i].Number != i + 1)
            {
                throw new InvalidOperationException(
                    $"Schema change {i + 1} is missing, or a number is used twice. Found '{changes[i].Name}' instead.");
            }
        }
    }

    private static SchemaChange Read(Assembly assembly, string fileName)
    {
        string name = fileName[..^FileExtension.Length];
        bool hasNumber = name.Length > NumberLength + 1
            && name[NumberLength] == '_'
            && int.TryParse(name.AsSpan(0, NumberLength), NumberStyles.None, CultureInfo.InvariantCulture, out _);

        if (!hasNumber)
        {
            throw new InvalidOperationException($"The schema change '{fileName}' must be named like '0001_name.sql'.");
        }

        using Stream stream = assembly.GetManifestResourceStream(fileName)!;
        using var reader = new StreamReader(stream);
        int number = int.Parse(name.AsSpan(0, NumberLength), NumberStyles.None, CultureInfo.InvariantCulture);
        return new SchemaChange(number, name[(NumberLength + 1)..], reader.ReadToEnd());
    }
}
