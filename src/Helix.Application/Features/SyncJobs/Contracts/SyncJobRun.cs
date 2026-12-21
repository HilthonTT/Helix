namespace Helix.Application.Features.SyncJobs.Contracts;

public sealed record SyncJobRun(
    bool DryRun,
    bool Cancelled,
    int Copied,
    long CopiedBytes,
    int Deleted,
    int Unchanged,
    int Failed,
    int Unreadable,
    bool DeletionsHeld,
    IReadOnlyList<string> Copies,
    IReadOnlyList<string> Deletions,
    int DeletionsLeft = 0,
    bool DeletionsHeldByFailures = false,
    int DeletionsUnconfirmed = 0)
{
    public bool HasChanges => Copies.Count > 0 || Deletions.Count > 0;
}
