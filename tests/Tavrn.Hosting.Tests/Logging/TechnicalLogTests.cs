using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Tavrn.Hosting.Logging;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Logging;

public sealed partial class TechnicalLogTests : IDisposable
{
    private readonly TemporaryFolder _temporary = new();
    private readonly TestClock _clock = new();

    public void Dispose()
    {
        _temporary.Dispose();
    }

    [Fact]
    public void OwnMessage_IsWrittenWithTimeLevelNameAndFields()
    {
        string[] lines = WriteLog(provider =>
        {
            ILogger logger = provider.CreateLogger("Tavrn.Example");
            Started(logger, 12);
        });

        Assert.Equal(["2027-01-15T12:00:00.000Z INFO Started Started in 12 ms."], lines);
    }

    [Fact]
    public void OwnMessage_BelowInformation_IsLeftOut()
    {
        string[] lines = WriteLog(provider =>
        {
            ILogger logger = provider.CreateLogger("Tavrn.Example");
            Detail(logger);
        });

        Assert.Empty(lines);
    }

    [Fact]
    public void MessageOfALibrary_IsWrittenWithoutItsText()
    {
        string[] lines = WriteLog(provider =>
        {
            ILogger logger = provider.CreateLogger("Some.Library");
            var kind = new EventId(7, "ConnectionRefused");
            logger.Log(LogLevel.Warning, kind, "Refused 203.0.113.9", null, (text, _) => text);
        });

        Assert.Equal(["2027-01-15T12:00:00.000Z WARN Some.Library/ConnectionRefused"], lines);
    }

    [Fact]
    public void MessageOfALibrary_BelowWarning_IsLeftOut()
    {
        string[] lines = WriteLog(provider =>
        {
            ILogger logger = provider.CreateLogger("Some.Library");
            logger.Log(LogLevel.Information, new EventId(1, "Listening"), "Listening", null, (text, _) => text);
        });

        Assert.Empty(lines);
    }

    [Fact]
    public void Error_IsWrittenWithItsKindButWithoutItsText()
    {
        string[] lines = WriteLog(provider =>
        {
            try
            {
                throw new InvalidOperationException("secret text", new FormatException("inner secret"));
            }
            catch (InvalidOperationException error)
            {
                ILogger logger = provider.CreateLogger("Tavrn.Example");
                Failed(logger, error);
            }
        });

        string log = string.Join('\n', lines);
        Assert.Contains("ERROR Failed Something failed.", log, StringComparison.Ordinal);
        Assert.Contains("System.InvalidOperationException", log, StringComparison.Ordinal);
        Assert.Contains("System.FormatException", log, StringComparison.Ordinal);
        Assert.Contains(nameof(Error_IsWrittenWithItsKindButWithoutItsText), log, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", log, StringComparison.Ordinal);
    }

    [Fact]
    public void NewDay_StartsANewFileAndDeletesFilesThatAreTooOld()
    {
        File.WriteAllText(_temporary.File("2027-01-01.log"), "old");
        File.WriteAllText(_temporary.File("2027-01-12.log"), "recent");
        File.WriteAllText(_temporary.File("notes.log"), "not ours");

        using (var provider = new TechnicalLogProvider(_temporary.Path, keepDays: 7, _clock))
        {
            ILogger logger = provider.CreateLogger("Tavrn.Example");
            Started(logger, 1);
            WaitForFile("2027-01-15.log");

            _clock.Now = _clock.Now.AddDays(1);
            Started(logger, 2);
        }

        string[] names = [.. Directory.GetFiles(_temporary.Path).Select(Path.GetFileName).Order()!];
        Assert.Equal(["2027-01-12.log", "2027-01-15.log", "2027-01-16.log", "notes.log"], names);
        Assert.Contains("in 2 ms", File.ReadAllText(_temporary.File("2027-01-16.log")), StringComparison.Ordinal);
    }

    [Fact]
    public void OldFileThatCannotBeDeleted_DoesNotStopTheLog()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Only Windows refuses to delete a file that another program has open.");
        }

        string oldFile = _temporary.File("2027-01-01.log");
        using var openElsewhere = new FileStream(oldFile, FileMode.Create, FileAccess.Write, FileShare.None);

        string[] lines = WriteLog(provider =>
        {
            ILogger logger = provider.CreateLogger("Tavrn.Example");
            Started(logger, 12);
        });

        Assert.Single(lines);
    }

    [Fact]
    public void ConsoleThatCannotBeWritten_DoesNotStopTheLog()
    {
        TextWriter console = Console.Out;
        Console.SetOut(new BrokenConsole());
        try
        {
            string[] lines = WriteLog(provider =>
            {
                ILogger logger = provider.CreateLogger("Tavrn.Example");
                Started(logger, 12);
            });

            Assert.Single(lines);
        }
        finally
        {
            Console.SetOut(console);
        }
    }

    [Fact]
    public void FullFile_SaysSoOnceAndGrowsNoFurther()
    {
        using (FileStream file = File.Create(_temporary.File("2027-01-15.log")))
        {
            file.SetLength((20 * 1024 * 1024) - 1);
        }

        string[] lines = WriteLog(provider =>
        {
            ILogger logger = provider.CreateLogger("Tavrn.Example");
            Started(logger, 1);
            Started(logger, 2);
        });

        Assert.Equal(2, lines.Length);
        Assert.EndsWith("Started in 1 ms.", lines[0], StringComparison.Ordinal);
        Assert.Contains("WARN LogFileFull", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void DatabaseError_IsWrittenWithItsNumberButWithoutItsText()
    {
        string[] lines = WriteLog(provider =>
        {
            ILogger logger = provider.CreateLogger("Tavrn.Example");
            Failed(logger, new SqliteException("secret text", 13));
        });

        string log = string.Join('\n', lines);
        Assert.Contains("SqliteException (SQLite error 13)", log, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", log, StringComparison.Ordinal);
    }

    [Fact]
    public void ManyLinesFromManyThreads_AreWrittenOrCountedAsDropped()
    {
        string[] lines = WriteLog(provider =>
        {
            ILogger logger = provider.CreateLogger("Tavrn.Example");
            Parallel.For(0, 5_000, number => Started(logger, number));
        });

        int written = lines.Count(line => line.Contains("Started in", StringComparison.Ordinal));
        int dropped = lines
            .Where(line => line.EndsWith("log lines were dropped.", StringComparison.Ordinal))
            .Sum(line => int.Parse(line.Split(' ')[3], System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(5_000, written + dropped);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Started in {DurationMs} ms.")]
    private static partial void Started(ILogger logger, long durationMs);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A detail.")]
    private static partial void Detail(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Something failed.")]
    private static partial void Failed(ILogger logger, Exception error);

    /// <summary>Runs the action against a new log, closes the log and returns the lines of today's file.</summary>
    private string[] WriteLog(Action<TechnicalLogProvider> action)
    {
        using (var provider = new TechnicalLogProvider(_temporary.Path, keepDays: 7, _clock))
        {
            action(provider);
        }

        string path = _temporary.File("2027-01-15.log");
        return File.Exists(path) ? File.ReadAllLines(path) : [];
    }

    private void WaitForFile(string name)
    {
        Assert.True(SpinWait.SpinUntil(() => File.Exists(_temporary.File(name)), TimeSpan.FromSeconds(5)));
    }

    /// <summary>Behaves like an output that goes to a file on a full disk.</summary>
    private sealed class BrokenConsole : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        public override void WriteLine(string? value)
        {
            throw new IOException("No space left on device");
        }
    }
}
