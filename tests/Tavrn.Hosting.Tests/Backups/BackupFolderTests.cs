using Tavrn.Hosting.Backups;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Backups;

public sealed class BackupFolderTests : IDisposable
{
    private static readonly BackupRetention s_retention = new(Days: 7, Weeks: 4);

    // A Friday.
    private static readonly DateTimeOffset s_now = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly TemporaryFolder _temporary = new();
    private readonly BackupFolder _folder;

    public BackupFolderTests()
    {
        _folder = new BackupFolder(_temporary.Path, "tavrn-node");
    }

    [Fact]
    public void CleanUp_AfterManyNights_KeepsSevenDaysAndFourWeeks()
    {
        DateTimeOffset lastNight = s_now.AddHours(-9);
        for (int night = 0; night < 90; night++)
        {
            Write(lastNight.AddDays(-night));
        }

        IReadOnlyList<StoredBackup> kept = _folder.CleanUp(s_retention, s_now);

        int[] ages = [.. kept.Select(backup => (lastNight - backup.CreatedAt).Days)];
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 12, 19, 26], ages);
    }

    [Fact]
    public void CleanUp_OfSeveralOnOneDay_KeepsTheNewest()
    {
        Write(s_now.AddHours(-2));
        Write(s_now.AddHours(-1));

        Assert.Equal(s_now.AddHours(-1), Assert.Single(_folder.CleanUp(s_retention, s_now)).CreatedAt);
    }

    [Fact]
    public void CleanUp_WhenAllAreTooOld_KeepsTheNewest()
    {
        Write(s_now.AddDays(-400));
        Write(s_now.AddDays(-500));

        Assert.Equal(s_now.AddDays(-400), Assert.Single(_folder.CleanUp(s_retention, s_now)).CreatedAt);
    }

    [Fact]
    public void CleanUp_RemovesUnfinishedOnesAndNothingElse()
    {
        Write(s_now);
        File.WriteAllText(_folder.PathFor(s_now) + ".new", "");
        string[] others =
        [
            "holiday.jpg",
            "tavrn-node-old.tavrn-backup",
            "tavrn-coordinator-20270101T000000Z.tavrn-backup",
        ];
        foreach (string other in others)
        {
            File.WriteAllText(_temporary.File(other), "");
        }

        Assert.Single(_folder.CleanUp(s_retention, s_now));

        Assert.Equal(others.Length + 1, Directory.GetFiles(_temporary.Path).Length);
    }

    [Fact]
    public void List_WithoutTheFolder_IsEmpty()
    {
        Assert.Empty(new BackupFolder(_temporary.File("missing"), "tavrn-node").List());
    }

    public void Dispose()
    {
        _temporary.Dispose();
    }

    private void Write(DateTimeOffset createdAt)
    {
        File.WriteAllText(_folder.PathFor(createdAt), "");
    }
}
