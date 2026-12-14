namespace Helix.Domain.SyncJobs;

public static class SyncJobErrors
{
    public static Error NotFound(Guid id) => Error.NotFound(
        "SyncJob.NotFound",
        $"The sync job with the specified Id = '{id}' was not found.",
        id);

    public static readonly Error NameRequired = Error.Problem(
        "SyncJob.NameRequired",
        "Give the sync job a name.");

    public static readonly Error NameNotUnique = Error.Conflict(
        "SyncJob.NameNotUnique",
        "Another sync job already has this name.");

    public static readonly Error UnknownMode = Error.Problem(
        "SyncJob.UnknownMode",
        "A sync job either copies or mirrors.");

    public static readonly Error UnknownComparison = Error.Problem(
        "SyncJob.UnknownComparison",
        "Files are compared either by size and time or by checksum.");

    public static readonly Error AlreadyRunning = Error.Conflict(
        "SyncJob.AlreadyRunning",
        "This sync job is already running.");
}
