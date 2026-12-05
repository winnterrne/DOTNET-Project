using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class MembershipRepository : GenericRepository<Membership>, IMembershipRepository
{
    public MembershipRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<Membership>> GetByMemberIdWithPlanAndFreezeAsync(
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Memberships
            .AsNoTrackingWithIdentityResolution()
            .Include(m => m.Branch)
            .Include(m => m.Plan)
                .ThenInclude(p => p.PlanBranches)
            .Include(m => m.FreezeRequests)
            .Where(m => m.MemberId == memberId)
            .OrderByDescending(m => m.EndDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Membership>> GetByMemberIdFullDetailsAsync(
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Memberships
            .AsNoTrackingWithIdentityResolution()
            .Include(m => m.Plan).ThenInclude(p => p.PlanBranches)
            .Include(m => m.Branch)
            .Include(m => m.FreezeRequests)
            .Include(m => m.Payments)
            .Where(m => m.MemberId == memberId)
            .OrderByDescending(m => m.StartDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<Membership?> GetByIdAndMemberIdWithDetailsAsync(
        Guid membershipId,
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Memberships
            .Include(m => m.Plan).ThenInclude(p => p.PlanBranches).ThenInclude(pb => pb.Branch)
            .Include(m => m.Branch)
            .Include(m => m.FreezeRequests)
            .Include(m => m.Payments)
            .FirstOrDefaultAsync(m => m.Id == membershipId && m.MemberId == memberId, cancellationToken);
    }

    public async Task<IReadOnlyList<Membership>> GetActiveByMemberIdWithPlanAsync(
        Guid memberId,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        return await _context.Memberships
            .Include(m => m.Plan)
            .Where(m => m.MemberId == memberId && m.Status == MembershipStatus.Active && m.EndDate >= nowUtc)
            .OrderByDescending(m => m.StartDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<Membership?> GetLatestValidGymMembershipAsync(
        Guid memberId,
        DateTime todayVn,
        Guid? excludeMembershipId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Memberships
            .Include(m => m.Plan)
            .Where(m => m.MemberId == memberId &&
                        m.Plan.PlanType.ToUpper() == "MEMBERSHIP" &&
                        (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
                        m.EndDate.Date >= todayVn);

        if (excludeMembershipId.HasValue)
            query = query.Where(m => m.Id != excludeMembershipId.Value);

        return await query
            .OrderByDescending(m => m.EndDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Membership>> GetAllWithPlanAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Memberships
            .AsNoTracking()
            .Include(m => m.Plan)
            .AsQueryable();

        if (branchId.HasValue)
            query = query.Where(m => m.BranchId == branchId.Value);

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Membership>> GetByMemberIdForUpdateAsync(
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Memberships
            .Include(m => m.Plan)
            .Where(m => m.MemberId == memberId)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Membership>> GetByMemberIdAsync(Guid memberId, CancellationToken ct = default)
        => await _context.Memberships
            .AsNoTracking()
            .Include(m => m.Plan)
            .Include(m => m.Branch)
            .Where(m => m.MemberId == memberId)
            .OrderByDescending(m => m.StartDate)
            .ToListAsync(ct);

    public async Task<Membership?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default)
        => await _context.Memberships
            .Include(m => m.Plan)
                .ThenInclude(p => p.PlanBranches)
            .Include(m => m.Branch)
            .FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<bool> HasActiveMembershipAsync(Guid memberId, string planType, DateTime onDate, CancellationToken ct = default)
    {
        var isPt = planType.Equals("PT", StringComparison.OrdinalIgnoreCase) || planType.Equals("PT_PACKAGE", StringComparison.OrdinalIgnoreCase);
        return await _context.Memberships.AnyAsync(m =>
            m.MemberId == memberId &&
            (isPt ? (m.Plan.PlanType == "PT" || m.Plan.PlanType == "PT_PACKAGE") : m.Plan.PlanType == planType) &&
            (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
            m.StartDate <= onDate && onDate <= m.EndDate &&
            !m.FreezeRequests.Any(fr =>
                fr.Status == FreezeRequestStatus.Approved &&
                fr.FromDate <= onDate && onDate <= fr.ToDate),
            ct);
    }

    public async Task<bool> HasAnyValidMembershipAsync(Guid memberId, string planType, DateTime onDate, CancellationToken ct = default)
    {
        var isPt = planType.Equals("PT", StringComparison.OrdinalIgnoreCase) || planType.Equals("PT_PACKAGE", StringComparison.OrdinalIgnoreCase);
        return await _context.Memberships.AnyAsync(m =>
            m.MemberId == memberId &&
            (isPt ? (m.Plan.PlanType == "PT" || m.Plan.PlanType == "PT_PACKAGE") : m.Plan.PlanType == planType) &&
            (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
            m.StartDate <= onDate && onDate <= m.EndDate,
            ct);
    }

    public async Task<List<Membership>> GetPendingByMemberAndTypeAsync(Guid memberId, string planType, CancellationToken ct = default)
    {
        var isPt = planType.Equals("PT", StringComparison.OrdinalIgnoreCase) || planType.Equals("PT_PACKAGE", StringComparison.OrdinalIgnoreCase);
        return await _context.Memberships
            .Include(m => m.Plan)
            .Where(m => m.MemberId == memberId &&
                        (isPt ? (m.Plan.PlanType == "PT" || m.Plan.PlanType == "PT_PACKAGE") : m.Plan.PlanType == planType) &&
                        m.Status == MembershipStatus.Pending)
            .ToListAsync(ct);
    }

    public async Task<List<Membership>> GetActiveMembershipsOnDateAsync(Guid memberId, DateTime onDate, CancellationToken ct = default)
        => await _context.Memberships
            .AsNoTracking()
            .Include(m => m.Plan)
                .ThenInclude(p => p.PlanBranches)
            .Where(m => m.MemberId == memberId &&
                        (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
                        m.StartDate <= onDate && onDate <= m.EndDate &&
                        !m.FreezeRequests.Any(fr =>
                            fr.Status == FreezeRequestStatus.Approved &&
                            fr.FromDate <= onDate && onDate <= fr.ToDate))
            .ToListAsync(ct);
}
