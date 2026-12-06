using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class FreezeRequestRepository : GenericRepository<FreezeRequest>, IFreezeRequestRepository
{
    public FreezeRequestRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<FreezeRequest>> GetByMemberIdWithDetailsAsync(
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return await _context.FreezeRequests
            .AsNoTrackingWithIdentityResolution()
            .Include(f => f.Membership).ThenInclude(m => m.Plan)
            .Include(f => f.Membership).ThenInclude(m => m.Branch)
            .Include(f => f.Membership).ThenInclude(m => m.FreezeRequests)
            .Include(f => f.Handler).ThenInclude(s => s!.User)
            .Where(f => f.Membership.MemberId == memberId)
            .OrderByDescending(f => f.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<FreezeRequest>> GetAllWithDetailsAsync(
        FreezeRequestStatus? status = null,
        Guid? branchId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.FreezeRequests
            .AsNoTrackingWithIdentityResolution()
            .Include(f => f.Membership).ThenInclude(m => m.Plan).ThenInclude(p => p.PlanBranches)
            .Include(f => f.Membership).ThenInclude(m => m.Branch)
            .Include(f => f.Membership).ThenInclude(m => m.Member).ThenInclude(mb => mb.User)
            .Include(f => f.Membership).ThenInclude(m => m.FreezeRequests)
            .Include(f => f.Handler).ThenInclude(s => s!.User)
            .AsQueryable();

        if (status.HasValue)
            query = query.Where(f => f.Status == status.Value);

        if (branchId.HasValue && branchId.Value != Guid.Empty)
        {
            var bId = branchId.Value;
            query = query.Where(f =>
                f.Membership.BranchId == bId ||
                (!f.Membership.BranchId.HasValue &&
                 (f.Membership.Plan.IsAllBranches || f.Membership.Plan.PlanBranches.Any(pb => pb.BranchId == bId))));
        }

        return await query
            .OrderBy(f => f.Status == FreezeRequestStatus.Pending ? 0 : 1)
            .ThenByDescending(f => f.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<FreezeRequest?> GetByIdWithFullDetailsAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _context.FreezeRequests
            .Include(f => f.Membership).ThenInclude(m => m.Plan).ThenInclude(p => p.PlanBranches)
            .Include(f => f.Membership).ThenInclude(m => m.Branch)
            .Include(f => f.Membership).ThenInclude(m => m.Member).ThenInclude(mb => mb.User)
            .Include(f => f.Membership).ThenInclude(m => m.FreezeRequests)
            .Include(f => f.Handler).ThenInclude(s => s!.User)
            .FirstOrDefaultAsync(f => f.Id == id, cancellationToken);
    }

    public async Task<int> CountPendingAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        var query = _context.FreezeRequests
            .AsNoTracking()
            .Where(f => f.Status == FreezeRequestStatus.Pending);

        if (branchId.HasValue && branchId.Value != Guid.Empty)
        {
            var bId = branchId.Value;
            query = query.Where(f =>
                f.Membership.BranchId == bId ||
                (!f.Membership.BranchId.HasValue &&
                 (f.Membership.Plan.IsAllBranches || f.Membership.Plan.PlanBranches.Any(pb => pb.BranchId == bId))));
        }

        return await query.CountAsync(cancellationToken);
    }
}
