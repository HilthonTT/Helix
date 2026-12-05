using Helix.App.Resources.Languages;
using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Core.NasSystems;
using System.Globalization;

namespace Helix.App.Common;

public static class NasText
{
    private static readonly string[] ByteUnits = ["B", "KB", "MB", "GB", "TB", "PB"];

    public static string Bytes(double bytes)
    {
        double value = Math.Max(0, bytes);
        int unit = 0;

        while (value >= 1000 && unit < ByteUnits.Length - 1)
        {
            value /= 1000;
            unit++;
        }

        string format = unit == 0 || value >= 100 ? "F0" : "F1";

        return $"{value.ToString(format, CultureInfo.CurrentCulture)} {ByteUnits[unit]}";
    }

    public static string Rate(double? bytesPerSecond) =>
        bytesPerSecond is double rate ? $"{Bytes(rate)}/s" : "–";

    public static string Percent(double? percent) =>
        percent is double value ? $"{Math.Round(value).ToString(CultureInfo.CurrentCulture)}%" : "–";

    public static string Temperature(double? celsius) =>
        celsius is double value ? $"{Math.Round(value).ToString(CultureInfo.CurrentCulture)} °C" : "–";

    public static string Uptime(TimeSpan uptime) => uptime.TotalDays >= 1
        ? string.Format(CultureInfo.CurrentCulture, AppResources.NasUptimeDays, (int)uptime.TotalDays, uptime.Hours)
        : string.Format(CultureInfo.CurrentCulture, AppResources.NasUptimeHours, uptime.Hours, uptime.Minutes);

    public static string DiskTitle(string slot) => slot.All(char.IsAsciiDigit)
        ? string.Format(CultureInfo.CurrentCulture, AppResources.NasDiskTitle, slot)
        : slot;

    public static string FanTitle(string name) => name.All(char.IsAsciiDigit)
        ? string.Format(CultureInfo.CurrentCulture, AppResources.NasFanTitle, name)
        : name;

    public static string PoolState(NasPoolState state) => state switch
    {
        NasPoolState.Normal => AppResources.NasPoolStateNormal,
        NasPoolState.Busy => AppResources.NasPoolStateBusy,
        NasPoolState.Rebuilding => AppResources.NasPoolStateRebuilding,
        NasPoolState.Warning => AppResources.NasPoolStateWarning,
        NasPoolState.Degraded => AppResources.NasPoolStateDegraded,
        NasPoolState.Corrupted => AppResources.NasPoolStateCorrupted,
        _ => AppResources.NasStateUnknown,
    };

    public static string PoolTone(NasPoolState state) => state switch
    {
        NasPoolState.Normal => Tones.Success,
        NasPoolState.Busy or NasPoolState.Rebuilding or NasPoolState.Warning => Tones.Warning,
        NasPoolState.Degraded or NasPoolState.Corrupted => Tones.Danger,
        _ => Tones.Neutral,
    };

    public static string DiskState(NasDiskState state) => state switch
    {
        NasDiskState.Normal => AppResources.NasDiskStateNormal,
        NasDiskState.Warning => AppResources.NasDiskStateWarning,
        NasDiskState.Critical => AppResources.NasDiskStateCritical,
        NasDiskState.Failure => AppResources.NasDiskStateFailure,
        NasDiskState.Locked => AppResources.NasDiskStateLocked,
        _ => AppResources.NasStateUnknown,
    };

    public static string DiskTone(NasDiskState state) => state switch
    {
        NasDiskState.Normal => Tones.Success,
        NasDiskState.Warning or NasDiskState.Locked => Tones.Warning,
        NasDiskState.Critical or NasDiskState.Failure => Tones.Danger,
        _ => Tones.Neutral,
    };

    public static string DiskKind(NasDiskKind kind) => kind switch
    {
        NasDiskKind.Hdd => "HDD",
        NasDiskKind.Ssd => "SSD",
        NasDiskKind.M2 => "M.2",
        NasDiskKind.External => AppResources.NasDiskKindExternal,
        _ => string.Empty,
    };

    public static string Issue(NasIssue issue)
    {
        string value = issue.Value is double number
            ? Math.Round(number).ToString(CultureInfo.CurrentCulture)
            : string.Empty;

        return issue.Kind switch
        {
            NasIssueKind.PoolCorrupted => Format(AppResources.NasIssuePoolCorrupted, issue.Subject),
            NasIssueKind.PoolDegraded => Format(AppResources.NasIssuePoolDegraded, issue.Subject),
            NasIssueKind.PoolWarning => Format(AppResources.NasIssuePoolWarning, issue.Subject),
            NasIssueKind.PoolRebuilding => Format(AppResources.NasIssuePoolRebuilding, issue.Subject),
            NasIssueKind.PoolNearlyFull => Format(AppResources.NasIssuePoolNearlyFull, issue.Subject, value),
            NasIssueKind.DiskFailing => Format(AppResources.NasIssueDiskFailing, DiskTitle(issue.Subject)),
            NasIssueKind.DiskWarning => Format(AppResources.NasIssueDiskWarning, DiskTitle(issue.Subject)),
            NasIssueKind.DiskHot => Format(AppResources.NasIssueDiskHot, DiskTitle(issue.Subject), value),
            NasIssueKind.CpuHot => Format(AppResources.NasIssueCpuHot, value),
            NasIssueKind.SystemHot => Format(AppResources.NasIssueSystemHot, value),
            NasIssueKind.FanAlert => Format(AppResources.NasIssueFanAlert, FanTitle(issue.Subject)),
            _ => issue.Kind.ToString(),
        };
    }

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, template, arguments);
}
