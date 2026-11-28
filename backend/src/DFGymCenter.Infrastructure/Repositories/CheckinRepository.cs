using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class CheckinRepository : GenericRepository<Checkin>, ICheckinRepository
{
    public CheckinRepository(AppDbContext context) : base(context)
    {
        
    }
    public async Task<Checkin?> GetOpenCheckinAsync(Guid memberId,Guid branchId, CancellationToken cancellationToken = default)
    {
        return await _context.Checkins
            .Include(c => c.Member)
                .ThenInclude(m => m.User)
            .Where(c => c.MemberId == memberId && c.BranchId == branchId && c.CheckOutAt == null)
            .OrderByDescending(c => c.CheckInAt)
            .FirstOrDefaultAsync(cancellationToken);
    }
    public async Task<Checkin?> GetRecentCheckinAsync(Guid memberId,Guid branchId, DateTime since, CancellationToken cancellationToken = default)
    {
        return await _context.Checkins
            .Include(c => c.Member)
                .ThenInclude(m => m.User)
            .Where(c => c.MemberId == memberId && c.BranchId == branchId && c.CheckInAt >= since)
            .OrderByDescending(c => c.CheckInAt)
            .FirstOrDefaultAsync(cancellationToken);
    }
    public async Task<IReadOnlyList<Checkin>> GetOpenCheckinByBranchAsync(Guid branchId, CancellationToken cancellationToken = default)
    {
        return await _context.Checkins
            .AsNoTracking()
            .Include(c => c.Member)
                .ThenInclude(m => m.User)
            .Where(c => c.BranchId == branchId && c.CheckOutAt == null)
            .OrderBy(c => c.CheckInAt)
            .ToListAsync(cancellationToken);
    }
    public async Task<int> CountOpenCheckinByBranchAsync(Guid branchId, CancellationToken cancellationToken = default)
    {
        return await _context.Checkins.CountAsync(
            c => c.BranchId == branchId && c.CheckOutAt == null, cancellationToken
        );
    }
    public async Task<IReadOnlyList<Checkin>> GetAutoCheckoutCandidateAsync(Guid branchId, CancellationToken cancellationToken = default)
    {
        return await _context.Checkins
            .Include(c => c.Member)
                .ThenInclude(m => m.User)
            .Where(c => c.BranchId == branchId && c.CheckOutAt == null)
            .ToListAsync(cancellationToken);
    }
    
}
