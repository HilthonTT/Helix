namespace Helix.Domain.NasSystems;

public interface INasSystemRepository
{
    Task<List<NasSystem>> GetAsNoTrackingAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<List<NasSystem>> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<NasSystem?> GetByIdAsync(Guid nasSystemId, CancellationToken cancellationToken = default);

    void Insert(NasSystem nasSystem);

    void Remove(NasSystem nasSystem);
}
