namespace Helix.Application.Features.Files.Contracts;

public sealed record DuplicateReport(IReadOnlyList<DuplicateSet> Sets, int Scanned, int Unreadable)
{
    public long WastedBytes => Sets.Sum(set => set.WastedBytes);
}
