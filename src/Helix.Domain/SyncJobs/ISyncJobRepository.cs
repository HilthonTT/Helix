namespace Helix.Domain.SyncJobs;

public interface ISyncJobRepository
{
    Task<List<SyncJob>> GetAsNoTrackingAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<SyncJob?> GetByIdAsync(Guid syncJobId, CancellationToken cancellationToken = default);

    Task<bool> IsNameUniqueAsync(Guid userId, string name, Guid? exceptId = null, CancellationToken cancellationToken = default);

    void Insert(SyncJob syncJob);

    void Remove(SyncJob syncJob);
}
