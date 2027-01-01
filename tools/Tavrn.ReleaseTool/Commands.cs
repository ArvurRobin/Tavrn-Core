using Tavrn.Hosting.Security;
using Tavrn.Hosting.Updates;

namespace Tavrn.ReleaseTool;

/// <summary>What the tool can do. It never contacts the internet.</summary>
internal sealed class Commands
{
    private const int Success = 0;
    private const int Failure = 1;

    private const string AboutKey =
        "Release key of Tavrn. Whoever has it and its password can publish updates for every Tavrn Node. Keep it "
        + "offline, and a copy of it in a second place.";

    private const string Usage = """
        Usage: Tavrn.ReleaseTool create-key <file>
               Tavrn.ReleaseTool sign <folder> --program <name> --version <version> --key <file>

          create-key   Creates the key for signing releases and protects it with a password. It shows the public half,
                       which belongs into the source code of the programs.
          sign         Describes all packages of a version that lie in the folder, and writes release.json and
                       release.json.sig next to them. All of these files are then published together.
        """;

    private readonly TextWriter _output;
    private readonly TextWriter _errors;
    private readonly TimeProvider _time;
    private readonly Func<string, string> _askPassword;
    private readonly Func<string, string?> _askNewPassword;

    public Commands(TextWriter output, TextWriter errors, TimeProvider time)
        : this(output, errors, time, ConsolePassword.Ask, ConsolePassword.AskForNew)
    {
    }

    /// <summary>Lets tests answer the questions.</summary>
    internal Commands(
        TextWriter output,
        TextWriter errors,
        TimeProvider time,
        Func<string, string> askPassword,
        Func<string, string?> askNewPassword)
    {
        _output = output;
        _errors = errors;
        _time = time;
        _askPassword = askPassword;
        _askNewPassword = askNewPassword;
    }

    public int Run(string[] arguments)
    {
        try
        {
            return arguments switch
            {
                ["create-key", string file] => CreateKey(file),
                ["sign", string folder, "--program", string name, "--version", string version, "--key", string key] =>
                    Sign(folder, name, version, key),
                _ => Refuse(Usage),
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return Refuse(error.Message);
        }
    }

    private int CreateKey(string file)
    {
        if (File.Exists(file))
        {
            return Refuse($"'{file}' already exists. A release key must never be replaced by accident.");
        }

        if (_askNewPassword("New password for the key") is not string password)
        {
            return Refuse(
                $"The password needs at least {PasswordRules.ShortestLength} characters, twice the same ones.");
        }

        using SigningKey key = SigningKey.Create();
        File.WriteAllBytes(file, RecoveryFile.Create(new RecoveryKeys(key, []), password, _time, AboutKey));
        _output.WriteLine("The key is ready. Its public half, which everybody may know:");
        _output.WriteLine(Convert.ToBase64String(key.PublicKey.Span));
        return Success;
    }

    private int Sign(string folder, string program, string version, string keyFile)
    {
        if (!ReleaseVersion.TryParse(version, out _))
        {
            return Refuse("The version must be three numbers, for example 1.4.0.");
        }

        ReleaseManifest manifest = ReleaseBuilder.Describe(folder, program, version, _time);
        if (manifest.Packages.Count == 0)
        {
            return Refuse($"There is no package like {program}-{version}-linux-x64.tar.gz in '{folder}'.");
        }

        byte[] file = File.ReadAllBytes(keyFile);
        string password = _askPassword("Password of the key");
        if (RecoveryFile.TryOpen(file, password, out RecoveryKeys? keys) != RecoveryFileProblem.None || keys is null)
        {
            return Refuse("The key cannot be opened. Is the password right?");
        }

        using (keys)
        {
            ReleaseBuilder.Sign(folder, manifest, keys.ProgramKey);
        }

        foreach (ReleasePackage package in manifest.Packages)
        {
            _output.WriteLine($"{package.System}: {package.File}, {package.Files.Count} files, {package.Sha256}");
        }

        _output.WriteLine($"Signed {program} {version}. Publish everything in '{folder}' together.");
        return Success;
    }

    private int Refuse(string reason)
    {
        _errors.WriteLine(reason);
        return Failure;
    }
}
