using Helix.App.Resources.Languages;
using Helix.Domain.Auditlogs;
using System.Globalization;

namespace Helix.App.Models;

public sealed record RecentEventDisplay
{
    internal RecentEventDisplay(Auditlog auditlog, DateTime utcNow)
    {
        AuditlogDisplay display = new(auditlog);

        Text = display.Description;
        ColorKey = ColorFor(auditlog.Action);
        When = Ago(utcNow - DateTime.SpecifyKind(auditlog.CreatedOnUtc, DateTimeKind.Utc));
        Timestamp = display.Timestamp;
        IsProblem = auditlog.Action is AuditAction.DriveDisconnected or AuditAction.DriveReconnectFailed;
    }

    public string Text { get; }

    public string ColorKey { get; }

    public string When { get; }

    public string Timestamp { get; }

    public bool IsProblem { get; }

    public static string ColorFor(AuditAction action) => action switch
    {
        AuditAction.DriveReconnected => "Success",
        AuditAction.DriveDisconnected => "Warning",
        AuditAction.DriveReconnectFailed => "Danger",
        AuditAction.DriveCreated => "Series1",
        AuditAction.DriveUpdated => "Series2",
        AuditAction.DriveDeleted => "Series4",
        _ => "TextFaint",
    };

    private static string Ago(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.FromMinutes(1))
        {
            return AppResources.TimeJustNow;
        }

        if (elapsed < TimeSpan.FromHours(1))
        {
            return string.Format(CultureInfo.CurrentCulture, AppResources.TimeMinutesAgo, (int)elapsed.TotalMinutes);
        }

        if (elapsed < TimeSpan.FromDays(1))
        {
            return string.Format(CultureInfo.CurrentCulture, AppResources.TimeHoursAgo, (int)elapsed.TotalHours);
        }

        return string.Format(CultureInfo.CurrentCulture, AppResources.TimeDaysAgo, (int)elapsed.TotalDays);
    }
}
