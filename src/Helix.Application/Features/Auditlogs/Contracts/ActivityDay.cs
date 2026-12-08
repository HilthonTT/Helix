using Helix.Domain.Auditlogs;

namespace Helix.Application.Features.Auditlogs.Contracts;

public sealed record ActivityDay(DateOnly Date, IReadOnlyDictionary<AuditAction, int> Counts)
{
    public int Total => Counts.Values.Sum();

    public int Count(AuditAction action) => Counts.TryGetValue(action, out int count) ? count : 0;
}
