using Helix.Domain.Auditlogs;

namespace Helix.Application.Features.Auditlogs.Contracts;

public sealed record ActivityTrend(
    int WindowDays,
    IReadOnlyList<ActivityDay> Days,
    IReadOnlyDictionary<AuditAction, int> Totals,
    int AffectedDrives)
{
    public int Total => Totals.Values.Sum();

    public double AveragePerDay => WindowDays <= 0 ? 0 : (double)Total / WindowDays;

    public int Count(AuditAction action) => Totals.TryGetValue(action, out int count) ? count : 0;
}
