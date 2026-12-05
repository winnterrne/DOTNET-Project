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
            .OrderBy(p => p.PlanType)
            .ThenBy(p => p.PriorityLevel)
            .ThenBy(p => p.Price)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<MembershipPlan>> GetAllWithBranchesAsync(
        string? planType,
        CancellationToken cancellationToken = default)
    {
        var query = _context.MembershipPlans
            .AsNoTracking()
            .Include(p => p.PlanBranches)
                .ThenInclude(pb => pb.Branch)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(planType) && !planType.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedType = planType.Trim().ToUpperInvariant();
            if (normalizedType is "PT" or "PT_PACKAGE")
            {
                query = query.Where(p => p.PlanType.ToUpper() == "PT" || p.PlanType.ToUpper() == "PT_PACKAGE");
            }
            else
            {
                query = query.Where(p => p.PlanType.ToUpper() == normalizedType);
            }
        }

        return await query
            .OrderBy(p => p.PlanType)
            .ThenBy(p => p.PriorityLevel)
            .ThenBy(p => p.Price)
            .ToListAsync(cancellationToken);
    }

    public async Task<MembershipPlan?> GetByIdWithBranchesAsync(Guid id, CancellationToken ct = default)
        => await _context.MembershipPlans
            .Include(p => p.PlanBranches)
                .ThenInclude(pb => pb.Branch)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<MembershipPlan?> GetByIdWithBranchesAsync(
        Guid id,
        bool asNoTracking,
        CancellationToken cancellationToken = default)
    {
        var query = _context.MembershipPlans
            .Include(p => p.PlanBranches)
                .ThenInclude(pb => pb.Branch)
            .AsQueryable();

        if (asNoTracking)
            query = query.AsNoTracking();

        return await query.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task<MembershipPlan?> GetByIdWithMembershipsAndBranchesAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _context.MembershipPlans
            .Include(p => p.Memberships)
            .Include(p => p.PlanBranches)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task AddPlanBranchAsync(PlanBranch planBranch, CancellationToken cancellationToken = default)
    {
        await _context.PlanBranches.AddAsync(planBranch, cancellationToken);
    }

    public void RemovePlanBranches(IEnumerable<PlanBranch> planBranches)
    {
        _context.PlanBranches.RemoveRange(planBranches);
    }
}
