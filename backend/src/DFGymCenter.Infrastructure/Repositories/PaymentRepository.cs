using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class PaymentRepository : GenericRepository<Payment>, IPaymentRepository
{
    public PaymentRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<Payment?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default)
        => await _context.Payments
            .Include(p => p.Membership).ThenInclude(m => m.Plan)
            .Include(p => p.Membership).ThenInclude(m => m.Branch)
            .Include(p => p.Membership).ThenInclude(m => m.Member).ThenInclude(mb => mb.User)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<Payment?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default)
        => await _context.Payments
            .Include(p => p.Membership).ThenInclude(m => m.Plan)
            .Include(p => p.Membership).ThenInclude(m => m.Branch)
            .Include(p => p.Membership).ThenInclude(m => m.Member).ThenInclude(mb => mb.User)
            .FirstOrDefaultAsync(p => p.IdempotencyKey == idempotencyKey, ct);

    public async Task<Payment?> GetByGatewayTxnCodeAsync(string gatewayTxnCode, CancellationToken ct = default)
        => await _context.Payments
            .Include(p => p.Membership).ThenInclude(m => m.Plan)
            .Include(p => p.Membership).ThenInclude(m => m.Branch)
            .Include(p => p.Membership).ThenInclude(m => m.Member).ThenInclude(mb => mb.User)
            .FirstOrDefaultAsync(p => p.GatewayTxnCode == gatewayTxnCode, ct);

    public async Task<List<Payment>> GetByMemberIdAsync(Guid memberId, CancellationToken ct = default)
        => await _context.Payments
            .AsNoTracking()
            .Include(p => p.Membership).ThenInclude(m => m.Plan)
            .Include(p => p.Membership).ThenInclude(m => m.Branch)
            .Include(p => p.Membership).ThenInclude(m => m.Member).ThenInclude(mb => mb.User)
            .Where(p => p.Membership.MemberId == memberId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Payment>> GetByMemberIdWithDetailsAsync(
        Guid memberId,
        CancellationToken cancellationToken = default)
        => await GetByMemberIdAsync(memberId, cancellationToken);

    public async Task<List<Payment>> GetAllWithDetailsAsync(Guid? branchId = null, PaymentStatus? status = null, CancellationToken ct = default)
    {
        var query = _context.Payments
            .AsNoTracking()
            .Include(p => p.Membership).ThenInclude(m => m.Plan)
            .Include(p => p.Membership).ThenInclude(m => m.Branch)
            .Include(p => p.Membership).ThenInclude(m => m.Member).ThenInclude(mb => mb.User)
            .AsQueryable();

        if (branchId.HasValue && branchId.Value != Guid.Empty)
            query = query.Where(p => p.Membership.BranchId == branchId.Value);

        if (status.HasValue)
            query = query.Where(p => p.Status == status.Value);

        return await query
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Payment>> GetAllWithDetailsAsync(
        Guid? branchId,
        int take,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Payments
            .AsNoTracking()
            .Include(p => p.Membership).ThenInclude(m => m.Plan)
            .Include(p => p.Membership).ThenInclude(m => m.Branch)
            .Include(p => p.Membership).ThenInclude(m => m.Member).ThenInclude(mb => mb.User)
            .AsQueryable();

        if (branchId.HasValue && branchId.Value != Guid.Empty)
            query = query.Where(p => p.Membership.BranchId == branchId.Value);

        return await query
            .OrderByDescending(p => p.CreatedAt)
            .Take(Math.Clamp(take, 1, 1000))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Payment>> GetCompletedWithDetailsAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Payments
            .AsNoTracking()
            .Include(p => p.Membership).ThenInclude(m => m.Plan)
            .Include(p => p.Membership).ThenInclude(m => m.Branch)
            .Include(p => p.Membership).ThenInclude(m => m.Member).ThenInclude(mb => mb.User)
            .Where(p => p.Status == PaymentStatus.Completed);

        if (branchId.HasValue && branchId.Value != Guid.Empty)
            query = query.Where(p => p.Membership.BranchId == branchId.Value);

        return await query
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Payment>> GetPendingByMembershipIdAsync(Guid membershipId, CancellationToken ct = default)
        => await _context.Payments
            .Where(p => p.MembershipId == membershipId && p.Status == PaymentStatus.Pending)
            .ToListAsync(ct);

    public async Task<bool> HasCompletedPaymentForMembershipAsync(Guid membershipId, CancellationToken ct = default)
        => await _context.Payments.AnyAsync(p =>
            p.MembershipId == membershipId && p.Status == PaymentStatus.Completed, ct);

    public async Task<List<Payment>> GetPendingExpiredBeforeAsync(DateTime cutoffUtc, CancellationToken ct = default)
        => await _context.Payments
            .Where(p => p.Status == PaymentStatus.Pending && p.CreatedAt <= cutoffUtc)
            .ToListAsync(ct);
}
