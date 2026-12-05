using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class GymRuleRepository : GenericRepository<GymRule>, IGymRuleRepository
{
    public GymRuleRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<List<GymRule>> GetRulesAsync(Guid? branchId = null, bool includeInactive = false, CancellationToken ct = default)
    {
        var query = _context.GymRules
            .AsNoTracking()
            .Include(r => r.Branch)
            .AsQueryable();

        if (!includeInactive)
            query = query.Where(r => r.IsActive);

        if (branchId.HasValue)
            query = query.Where(r => r.BranchId == branchId.Value || r.BranchId == null);

        return await query
            .OrderBy(r => r.BranchId == null ? 0 : 1)
            .ThenByDescending(r => r.UpdatedAt ?? r.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<GymRule?> GetByIdWithBranchAsync(Guid id, CancellationToken ct = default)
        => await _context.GymRules
            .Include(r => r.Branch)
            .FirstOrDefaultAsync(r => r.Id == id, ct);
}
