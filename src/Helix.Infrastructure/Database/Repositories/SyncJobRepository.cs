using Helix.Domain.SyncJobs;
using Microsoft.EntityFrameworkCore;

namespace Helix.Infrastructure.Database.Repositories;

internal sealed class SyncJobRepository(AppDbContext context) : ISyncJobRepository
{
    public Task<List<SyncJob>> GetAsNoTrackingAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return context
            .SyncJobs
            .Where(j => j.UserId == userId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public Task<SyncJob?> GetByIdAsync(Guid syncJobId, CancellationToken cancellationToken = default)
    {
        return context
            .SyncJobs
            .FirstOrDefaultAsync(j => j.Id == syncJobId, cancellationToken);
    }

    public async Task<bool> IsNameUniqueAsync(
        Guid userId,
        string name,
        Guid? exceptId = null,
        CancellationToken cancellationToken = default)
    {
        return !await context
            .SyncJobs
            .Where(j => j.UserId == userId)
            .Where(j => exceptId == null || j.Id != exceptId)
            .AnyAsync(j => EF.Functions.Collate(j.Name, "NOCASE") == name, cancellationToken);
    }

    public void Insert(SyncJob syncJob)
    {
        context.SyncJobs.Add(syncJob);
    }

    public void Remove(SyncJob syncJob)
    {
        context.SyncJobs.Remove(syncJob);
    }
}
