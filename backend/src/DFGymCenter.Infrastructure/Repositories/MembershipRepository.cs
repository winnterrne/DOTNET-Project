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
        => await _context.Memberships.AnyAsync(m =>
            m.MemberId == memberId &&
            m.Plan.PlanType == planType &&
            (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
            m.StartDate <= onDate && onDate <= m.EndDate &&
            !m.FreezeRequests.Any(fr =>
                fr.Status == FreezeRequestStatus.Approved &&
                fr.FromDate <= onDate && onDate <= fr.ToDate),
            ct);

    public async Task<bool> HasAnyValidMembershipAsync(Guid memberId, string planType, DateTime onDate, CancellationToken ct = default)
        => await _context.Memberships.AnyAsync(m =>
            m.MemberId == memberId &&
            m.Plan.PlanType == planType &&
            (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
            m.StartDate <= onDate && onDate <= m.EndDate,
            ct);

    public async Task<List<Membership>> GetPendingByMemberAndTypeAsync(Guid memberId, string planType, CancellationToken ct = default)
        => await _context.Memberships
            .Include(m => m.Plan)
            .Where(m => m.MemberId == memberId &&
                        m.Plan.PlanType == planType &&
                        m.Status == MembershipStatus.Pending)
            .ToListAsync(ct);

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
