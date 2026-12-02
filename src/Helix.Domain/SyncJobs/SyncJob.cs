namespace Helix.Domain.SyncJobs;

public sealed class SyncJob : Entity, IAuditable
{
    public const int MaximumNameLength = 100;

    private SyncJob(
        Guid id,
        Guid userId,
        string name,
        string sourcePath,
        string destinationPath,
        SyncMode mode,
        FileComparison comparison)
        : base(id)
    {
        Ensure.NotNullOrEmpty(id, nameof(id));
        Ensure.NotNullOrEmpty(userId, nameof(userId));
        Ensure.NotNullOrEmpty(name, nameof(name));
        Ensure.NotNullOrEmpty(sourcePath, nameof(sourcePath));
        Ensure.NotNullOrEmpty(destinationPath, nameof(destinationPath));

        UserId = userId;
        Name = name.Trim();
        SourcePath = sourcePath.Trim();
        DestinationPath = destinationPath.Trim();
        Mode = mode;
        Comparison = comparison;

        DateTime utcNow = DateTime.UtcNow;

        CreatedOnUtc = utcNow;
        ModifiedOnUtc = utcNow;
    }

    private SyncJob()
    {
        Name = null!;
        SourcePath = null!;
        DestinationPath = null!;
    }

    public Guid UserId { get; private set; }

    public string Name { get; private set; }

    public string SourcePath { get; private set; }

    public string DestinationPath { get; private set; }

    public SyncMode Mode { get; private set; }

    public FileComparison Comparison { get; private set; }

    public DateTime? LastRunOnUtc { get; private set; }

    public int LastRunCopied { get; private set; }

    public int LastRunDeleted { get; private set; }

    public int LastRunFailed { get; private set; }

    public DateTime CreatedOnUtc { get; set; }

    public DateTime? ModifiedOnUtc { get; set; }

    public bool Mirrors => Mode == SyncMode.Mirror;

    public static SyncJob Create(
        Guid userId,
        string name,
        string sourcePath,
        string destinationPath,
        SyncMode mode,
        FileComparison comparison) =>
        new(Guid.CreateVersion7(), userId, name, sourcePath, destinationPath, mode, comparison);

    public void Update(
        string name,
        string sourcePath,
        string destinationPath,
        SyncMode mode,
        FileComparison comparison)
    {
        Ensure.NotNullOrEmpty(name, nameof(name));
        Ensure.NotNullOrEmpty(sourcePath, nameof(sourcePath));
        Ensure.NotNullOrEmpty(destinationPath, nameof(destinationPath));

        Name = name.Trim();
        SourcePath = sourcePath.Trim();
        DestinationPath = destinationPath.Trim();
        Mode = mode;
        Comparison = comparison;
    }

    public void RecordRun(DateTime utcNow, int copied, int deleted, int failed)
    {
        LastRunOnUtc = utcNow;
        LastRunCopied = copied;
        LastRunDeleted = deleted;
        LastRunFailed = failed;
    }
}
