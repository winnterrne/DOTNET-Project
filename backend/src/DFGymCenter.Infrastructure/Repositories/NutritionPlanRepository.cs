using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class NutritionPlanRepository : GenericRepository<NutritionPlan>, INutritionPlanRepository
{
    public NutritionPlanRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<NutritionPlan>> GetByMemberIdAsync(
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return await _context.NutritionPlans
            .AsNoTracking()
            .Include(n => n.Measurement)
                .ThenInclude(m => m!.Values)
                    .ThenInclude(v => v.MetricType)
            .Where(n => n.MemberId == memberId)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync(cancellationToken);
    }
}
