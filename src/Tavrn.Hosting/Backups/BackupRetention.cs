namespace Tavrn.Hosting.Backups;

/// <summary>How long backups are kept. What people have deleted stays in them until then.</summary>
/// <param name="Days">For so many days, the newest backup of each day is kept.</param>
/// <param name="Weeks">For so many weeks before the current one, the newest backup of each week is kept.</param>
public sealed record BackupRetention(int Days, int Weeks)
{
    private const int DaysPerWeek = 7;

    /// <summary>Returns the backups that are not needed any more. The newest one always stays.</summary>
    public IReadOnlyList<StoredBackup> FindExpired(IEnumerable<StoredBackup> backups, DateTimeOffset now)
    {
        int today = NumberOfDay(now);
        var coveredDays = new HashSet<int>();
        var coveredWeeks = new HashSet<int>();
        var expired = new List<StoredBackup>();
        foreach (StoredBackup backup in backups.OrderByDescending(backup => backup.CreatedAt))
        {
            bool isNewest = coveredDays.Count == 0;
            int day = NumberOfDay(backup.CreatedAt);
            int week = NumberOfWeek(day);

            // Both are always noted, so that an older backup of the same day or week does not take the place.
            bool isDaily = coveredDays.Add(day) && today - day < Days;
            bool isWeekly = coveredWeeks.Add(week) && NumberOfWeek(today) - week <= Weeks;
            if (!isNewest && !isDaily && !isWeekly)
            {
                expired.Add(backup);
            }
        }

        return expired;
    }

    private static int NumberOfDay(DateTimeOffset time)
    {
        return DateOnly.FromDateTime(time.UtcDateTime).DayNumber;
    }

    /// <summary>Day 0 was a Monday, so weeks begin on Monday.</summary>
    private static int NumberOfWeek(int day)
    {
        return day / DaysPerWeek;
    }
}
