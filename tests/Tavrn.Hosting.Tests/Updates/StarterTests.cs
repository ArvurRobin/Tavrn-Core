using System.ComponentModel;
using Microsoft.Data.Sqlite;
using Tavrn.Hosting.Storage;
using Tavrn.Hosting.Updates;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Updates;

public sealed class StarterTests : IDisposable
{
    private const string OwnPath = "own-program";

    private static readonly Version s_next = new(1, 2, 3);

    private readonly TestReleases _releases = new();
    private readonly TemporaryFolder _folder = new();
    private readonly CancellationTokenSource _stopping = new();
    private readonly DataFolder _dataFolder;
    private readonly UpdateFiles _files;
    private readonly InstalledPrograms _programs;
    private readonly List<TestProgram> _started = [];
    private int _readyReports;

    public StarterTests()
    {
        _dataFolder = DataFolder.Open(_folder.File("data"));
        _files = new UpdateFiles(_dataFolder);
        _programs = new InstalledPrograms(_files.ProgramFolder, _releases.Trust);
        WriteDatabase("before");
    }

    [Fact]
    public async Task Run_WithoutUpdates_StartsTheOwnVersionAndReturnsItsExitCode()
    {
        int exitCode = await RunAsync(program =>
        {
            StarterLink.ReportReady(_dataFolder);
            EndSoon(program, 2);
        });

        Assert.Equal(2, exitCode);
        TestProgram program = Assert.Single(_started);
        Assert.Equal(OwnPath, program.Path);
        Assert.Equal(["--data-folder", "x", StarterLink.StartedArgument], program.Arguments);
    }

    [Fact]
    public async Task Run_WhenAskedToStop_StopsTheProgram()
    {
        int exitCode = await RunAsync(program => _stopping.Cancel());

        Assert.Equal(0, exitCode);
        Assert.False(Assert.Single(_started).WasKilled);
    }

    [Fact]
    public async Task Run_WhenTheProgramDoesNotStop_EndsIt()
    {
        await RunAsync(program => _stopping.Cancel(), ignoresStop: true);

        Assert.True(Assert.Single(_started).WasKilled);
    }

    [Fact]
    public async Task Run_WithAPreparedVersionThatWorks_KeepsIt()
    {
        Install(s_next);
        _files.Prepare(s_next);

        await RunAsync(program =>
        {
            WriteDatabase("after");
            StarterLink.ReportReady(_dataFolder);
            EndSoon(program, 0);
        });

        TestProgram program = Assert.Single(_started);
        Assert.Contains(StarterLink.ClosedArgument, program.Arguments);
        Assert.True(program.IsOpen);
        Assert.Equal(1, _readyReports);
        Assert.Equal(new UpdateState { Current = "1.2.3" }, _files.Load());
        Assert.Equal("after", ReadDatabase());
        Assert.False(File.Exists(Path.Combine(_dataFolder.Path, "before-update.db")));
    }

    [Theory]
    [InlineData("ends")]
    [InlineData("hangs")]
    [InlineData("cannot run")]
    public async Task Run_WithAPreparedVersionThatIsBroken_GoesBackWithTheOldDatabase(string problem)
    {
        Install(s_next);
        _files.Prepare(s_next);

        int exitCode = await RunAsync(program =>
        {
            if (program.Path == OwnPath)
            {
                Assert.Equal("before", ReadDatabase());
                EndSoon(program, 0);
                return;
            }

            WriteDatabase("broken");
            Break(program, problem);
        });

        Assert.Equal(0, exitCode);
        Assert.Equal(OwnPath, _started[^1].Path);
        Assert.Equal(new UpdateState { Failed = "1.2.3" }, _files.Load());
        Assert.DoesNotContain(_started, program => program.IsOpen);
    }

    [Fact]
    public async Task Run_AfterAPowerCutDuringTheTrial_GoesBack()
    {
        Install(s_next);
        _files.Prepare(s_next);
        _files.Save(_files.Load() with { IsTrying = true });
        WriteDatabase("half");

        await RunAsync(program => EndSoon(program, 0));

        Assert.Equal(OwnPath, Assert.Single(_started).Path);
        Assert.Equal("before", ReadDatabase());
        Assert.Equal("1.2.3", _files.Load().Failed);
    }

    [Fact]
    public async Task Run_WhenTheProgramHasPreparedAVersion_StartsThat()
    {
        await RunAsync(program =>
        {
            StarterLink.ReportReady(_dataFolder);
            if (program.Path == OwnPath)
            {
                Install(s_next);
                _files.Prepare(s_next);
                EndSoon(program, StarterLink.UpdateExitCode);
                return;
            }

            EndSoon(program, 0);
        });

        Assert.Equal(2, _started.Count);
        Assert.Equal(_programs.FindStart(s_next), _started[1].Path);
    }

    [Theory]
    [InlineData("1.2.3", true)]
    [InlineData("1.0.0", false)]
    public async Task Run_WithADownloadedVersion_StartsTheNewer(string downloaded, bool isStarted)
    {
        Version version = Version.Parse(downloaded);
        Install(version);
        string path = _programs.FindStart(version)!;
        _files.Save(new UpdateState { Current = downloaded });

        await RunAsync(program => EndSoon(program, 0));

        Assert.Equal(isStarted ? path : OwnPath, Assert.Single(_started).Path);
    }

    [Fact]
    public async Task Run_WithADamagedDownload_StartsTheOwnVersion()
    {
        Install(s_next);
        File.AppendAllText(_programs.FindStart(s_next)!, "x");
        _files.Save(new UpdateState { Current = "1.2.3" });

        await RunAsync(program => EndSoon(program, 0));

        Assert.Equal(OwnPath, Assert.Single(_started).Path);
    }

    public void Dispose()
    {
        _stopping.Dispose();
        _releases.Dispose();
        _folder.Dispose();
    }

    private static void Break(TestProgram program, string problem)
    {
        switch (problem)
        {
            case "ends":
                program.End(1);
                break;
            case "cannot run":
                throw new Win32Exception("Exec format error");
            default:
                // Never reports that it is ready.
                break;
        }
    }

    /// <summary>Ends the program once the starter has seen that it is ready.</summary>
    private static void EndSoon(TestProgram program, int exitCode)
    {
        _ = Task.Delay(TimeSpan.FromMilliseconds(300)).ContinueWith(
            _ => program.End(exitCode),
            TaskScheduler.Default);
    }

    private async Task<int> RunAsync(Action<TestProgram> started, bool ignoresStop = false)
    {
        var options = new StarterOptions(
            _dataFolder,
            _releases.Trust,
            new Version(1, 1, 0),
            OwnPath,
            ["--data-folder", "x"])
        {
            TrialLimit = TimeSpan.FromSeconds(1),
            StopLimit = TimeSpan.FromMilliseconds(100),
        };
        var starter = new Starter(options, () => _readyReports++, (path, arguments) =>
        {
            var program = new TestProgram(path, arguments) { IgnoresStop = ignoresStop };
            _started.Add(program);
            started(program);
            return program;
        });
        return await starter.RunAsync(_stopping.Token).WaitAsync(TimeSpan.FromSeconds(30));
    }

    private void Install(Version version)
    {
        string text = version.ToString();
        _programs.Install(_releases.Publish(text), _releases.PackageFile(text));
    }

    private void WriteDatabase(string content)
    {
        using SqliteConnection connection = OpenDatabase();
        connection.Run("DROP TABLE IF EXISTS content");
        connection.Run($"CREATE TABLE content AS SELECT '{content}' AS value");
    }

    private object? ReadDatabase()
    {
        using SqliteConnection connection = OpenDatabase();
        return connection.ReadValue("SELECT value FROM content");
    }

    private SqliteConnection OpenDatabase()
    {
        var connection = new SqliteConnection($"Data Source={_dataFolder.DatabaseFile};Pooling=False");
        connection.Open();
        return connection;
    }
}
