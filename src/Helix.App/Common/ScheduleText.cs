using Helix.App.Resources.Languages;
using Helix.Domain.Schedules;
using System.Globalization;

namespace Helix.App.Common;

internal static class ScheduleText
{
    public static string Title(ScheduleAction action, string? targetName) => (action, targetName) switch
    {
        (ScheduleAction.RunSyncJob, _) => string.Format(AppResources.ScheduleRunSyncJob, targetName ?? string.Empty),
        (ScheduleAction.Disconnect, null) => AppResources.ScheduleDisconnectAll,
        (ScheduleAction.Disconnect, _) => string.Format(AppResources.ScheduleDisconnectGroup, targetName),
        (_, null) => AppResources.ScheduleConnectAll,
        _ => string.Format(AppResources.ScheduleConnectGroup, targetName),
    };

    public static string Ran(ScheduleAction action, string? groupName) => (action, groupName) switch
    {
        (ScheduleAction.RunSyncJob, _) => Title(action, groupName),
        (ScheduleAction.Disconnect, null) => AppResources.ScheduleRanDisconnectAll,
        (ScheduleAction.Disconnect, _) => string.Format(AppResources.ScheduleRanDisconnectGroup, groupName),
        (_, null) => AppResources.ScheduleRanConnectAll,
        _ => string.Format(AppResources.ScheduleRanConnectGroup, groupName),
    };

    public static ScheduleAction ActionAt(int index) => index switch
    {
        1 => ScheduleAction.Disconnect,
        2 => ScheduleAction.RunSyncJob,
        _ => ScheduleAction.Connect,
    };

    public static int IndexOf(ScheduleAction action) => action switch
    {
        ScheduleAction.Disconnect => 1,
        ScheduleAction.RunSyncJob => 2,
        _ => 0,
    };

    public static List<string> ActionNames() =>
    [
        AppResources.ScheduleActionConnect,
        AppResources.ScheduleActionDisconnect,
        AppResources.ScheduleActionRunSyncJob,
    ];

    public static string When(ScheduleDays days, TimeOnly time) =>
        string.Format(AppResources.ScheduleWhen, Days(days), time.ToString("t", CultureInfo.CurrentCulture));

    public static string NextRun(DateTime occurrenceUtc, DateTime utcNow, TimeZoneInfo zone)
    {
        DateTime local = ToLocal(occurrenceUtc, zone);
        int daysAhead = (local.Date - ToLocal(utcNow, zone).Date).Days;

        string day = daysAhead switch
        {
            0 => AppResources.ScheduleToday,
            1 => AppResources.ScheduleTomorrow,
            < 7 => DayName(local.DayOfWeek),
            _ => local.ToString("d", CultureInfo.CurrentCulture),
        };

        string when = string.Format(AppResources.ScheduleWhen, day, local.ToString("t", CultureInfo.CurrentCulture));

        return string.Format(AppResources.ScheduleNextRun, when);
    }

    public static string LastRan(DateTime occurrenceUtc, TimeZoneInfo zone) =>
        string.Format(AppResources.ScheduleLastRan, ToLocal(occurrenceUtc, zone).ToString("g", CultureInfo.CurrentCulture));

    public static string Days(ScheduleDays days) => (days & ScheduleDays.Everyday) switch
    {
        ScheduleDays.Everyday => AppResources.ScheduleEveryDay,
        ScheduleDays.Weekdays => AppResources.ScheduleWeekdays,
        ScheduleDays.Weekend => AppResources.ScheduleWeekends,
        _ => string.Join(", ", WeekInCultureOrder()
            .Where(day => days.Includes(day))
            .Select(ShortName)),
    };

    public static IEnumerable<DayOfWeek> WeekInCultureOrder()
    {
        DayOfWeek first = Culture.DateTimeFormat.FirstDayOfWeek;

        return Enumerable.Range(0, 7).Select(offset => (DayOfWeek)(((int)first + offset) % 7));
    }

    public static string ShortName(DayOfWeek day) =>
        Culture.DateTimeFormat.GetAbbreviatedDayName(day);

    public static string DayName(DayOfWeek day) =>
        Culture.DateTimeFormat.GetDayName(day);

    private static DateTime ToLocal(DateTime utc, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);

    private static CultureInfo Culture => AppResources.Culture ?? CultureInfo.CurrentUICulture;
}
