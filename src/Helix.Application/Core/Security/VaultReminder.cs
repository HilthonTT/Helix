namespace Helix.Application.Core.Security;

public static class VaultReminder
{
    public static readonly TimeSpan ExportLifetime = TimeSpan.FromDays(90);

    public static readonly TimeSpan QuietPeriod = TimeSpan.FromDays(30);

    public static bool IsDue(DateTime utcNow, DateTime? lastExportUtc, DateTime? lastReminderUtc, int driveCount) =>
        driveCount > 0 &&
        IsOlderThan(ExportLifetime, lastExportUtc, utcNow) &&
        IsOlderThan(QuietPeriod, lastReminderUtc, utcNow);

    private static bool IsOlderThan(TimeSpan age, DateTime? moment, DateTime utcNow) =>
        moment is not DateTime value || utcNow - value >= age;
}
