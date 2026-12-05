using Helix.Domain.NasSystems;
using Microsoft.EntityFrameworkCore;

namespace Helix.Infrastructure.Database.Repositories;

internal sealed class NasSystemRepository(AppDbContext context) : INasSystemRepository
{
    public Task<List<NasSystem>> GetAsNoTrackingAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return context
            .NasSystems
            .Where(s => s.UserId == userId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public Task<NasSystem?> GetByIdAsync(Guid nasSystemId, CancellationToken cancellationToken = default)
    {
        return context
            .NasSystems
            .FirstOrDefaultAsync(s => s.Id == nasSystemId, cancellationToken);
    }

    public Task<List<NasSystem>> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return context
            .NasSystems
            .Where(s => s.UserId == userId)
            .ToListAsync(cancellationToken);
    }

    public void Insert(NasSystem nasSystem)
    {
        context.NasSystems.Add(nasSystem);
    }

    public void Remove(NasSystem nasSystem)
    {
        context.NasSystems.Remove(nasSystem);
    }
}
