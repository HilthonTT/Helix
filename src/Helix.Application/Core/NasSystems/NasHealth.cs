using Helix.Application.Abstractions.NasSystems;

namespace Helix.Application.Core.NasSystems;

public static class NasHealth
{
    public const double PoolNearlyFullPercent = 90;

    public const double PoolFullPercent = 97;

    public const double DiskHotCelsius = 55;

    public const double DiskCriticalCelsius = 62;

    public const double CpuHotCelsius = 85;

    public const double CpuCriticalCelsius = 95;

    public const double SystemHotCelsius = 60;

    public static IReadOnlyList<NasIssue> Evaluate(NasSystemStatus status)
    {
        List<NasIssue> issues = [];

        foreach (NasPool pool in status.Pools)
        {
            NasIssue? state = pool.State switch
            {
                NasPoolState.Corrupted => new NasIssue(NasIssueKind.PoolCorrupted, NasIssueSeverity.Critical, pool.Name, null),
                NasPoolState.Degraded => new NasIssue(NasIssueKind.PoolDegraded, NasIssueSeverity.Critical, pool.Name, null),
                NasPoolState.Warning => new NasIssue(NasIssueKind.PoolWarning, NasIssueSeverity.Warning, pool.Name, null),
                NasPoolState.Rebuilding => new NasIssue(NasIssueKind.PoolRebuilding, NasIssueSeverity.Warning, pool.Name, null),
                _ => null,
            };

            if (state is not null)
            {
                issues.Add(state);
            }

            if (pool.TotalBytes > 0 && pool.UsedPercent >= PoolNearlyFullPercent)
            {
                issues.Add(new NasIssue(
                    NasIssueKind.PoolNearlyFull,
                    pool.UsedPercent >= PoolFullPercent ? NasIssueSeverity.Critical : NasIssueSeverity.Warning,
                    pool.Name,
                    Math.Round(pool.UsedPercent)));
            }
        }

        foreach (NasDisk disk in status.Disks)
        {
            switch (disk.State)
            {
                case NasDiskState.Critical or NasDiskState.Failure:
                    issues.Add(new NasIssue(NasIssueKind.DiskFailing, NasIssueSeverity.Critical, disk.Slot, null));
                    break;
                case NasDiskState.Warning:
                    issues.Add(new NasIssue(NasIssueKind.DiskWarning, NasIssueSeverity.Warning, disk.Slot, null));
                    break;
            }

            if (disk.TemperatureCelsius is double temperature && temperature >= DiskHotCelsius)
            {
                issues.Add(new NasIssue(
                    NasIssueKind.DiskHot,
                    temperature >= DiskCriticalCelsius ? NasIssueSeverity.Critical : NasIssueSeverity.Warning,
                    disk.Slot,
                    Math.Round(temperature)));
            }
        }

        if (status.CpuTemperatureCelsius is double cpu && cpu >= CpuHotCelsius)
        {
            issues.Add(new NasIssue(
                NasIssueKind.CpuHot,
                cpu >= CpuCriticalCelsius ? NasIssueSeverity.Critical : NasIssueSeverity.Warning,
                string.Empty,
                Math.Round(cpu)));
        }

        if (status.SystemTemperatureCelsius is double system && system >= SystemHotCelsius)
        {
            issues.Add(new NasIssue(NasIssueKind.SystemHot, NasIssueSeverity.Warning, string.Empty, Math.Round(system)));
        }

        foreach (NasFan fan in status.Fans.Where(fan => fan.HasAlert))
        {
            issues.Add(new NasIssue(NasIssueKind.FanAlert, NasIssueSeverity.Warning, fan.Name, fan.Rpm));
        }

        return [.. issues
            .OrderByDescending(issue => issue.Severity)
            .ThenBy(issue => issue.Kind)
            .ThenBy(issue => issue.Subject, StringComparer.OrdinalIgnoreCase)];
    }
}
