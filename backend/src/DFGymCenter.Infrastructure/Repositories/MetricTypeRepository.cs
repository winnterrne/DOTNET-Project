using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class MetricTypeRepository : GenericRepository<MetricType>, IMetricTypeRepository
{
    public MetricTypeRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<MetricType>> GetActiveOrderedAsync(CancellationToken cancellationToken = default)
    {
        return await _context.MetricTypes
            .AsNoTracking()
            .Where(m => m.IsActive)
            .OrderBy(m => m.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MetricType>> GetAllOrderedAsync(CancellationToken cancellationToken = default)
    {
        return await _context.MetricTypes
            .AsNoTracking()
            .OrderBy(m => m.Name)
            .ToListAsync(cancellationToken);
    }
}
