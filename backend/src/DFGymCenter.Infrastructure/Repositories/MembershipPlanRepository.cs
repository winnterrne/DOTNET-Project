using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class MembershipPlanRepository : GenericRepository<MembershipPlan>, IMembershipPlanRepository
{
    public MembershipPlanRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<List<MembershipPlan>> GetAllWithBranchesAsync(CancellationToken ct = default)
        => await _context.MembershipPlans
            .AsNoTracking()
            .Include(p => p.PlanBranches)
                .ThenInclude(pb => pb.Branch)
            .OrderBy(p => p.PriorityLevel)
            .ThenBy(p => p.Price)
            .ToListAsync(ct);

    public async Task<MembershipPlan?> GetByIdWithBranchesAsync(Guid id, CancellationToken ct = default)
        => await _context.MembershipPlans
            .Include(p => p.PlanBranches)
                .ThenInclude(pb => pb.Branch)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
}
