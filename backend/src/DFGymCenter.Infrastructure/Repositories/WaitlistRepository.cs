using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class WaitlistRepository : GenericRepository<WaitlistEntry>, IWaitlistRepository
{
    public WaitlistRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<WaitlistEntry?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.WaitlistEntries
            .Include(w => w.Member)
                .ThenInclude(m => m.User)
            .Include(w => w.ClassSession)
                .ThenInclude(cs => cs.GymClass)
                    .ThenInclude(gc => gc.Branch)
            .FirstOrDefaultAsync(w => w.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<WaitlistEntry>> GetWaitingEntriesBySessionAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        // Lớp đầy → Waitlist_Entries (Priority_Level giảm dần, Registered_At tăng dần)
        return await _context.WaitlistEntries
            .Include(w => w.Member)
                .ThenInclude(m => m.User)
            .Include(w => w.ClassSession)
            .Where(w => w.ClassSessionId == sessionId && w.Status == "WAITING")
            .OrderByDescending(w => w.PriorityLevel)
            .ThenBy(w => w.RegisteredAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WaitlistEntry>> GetByMemberIdWithDetailsAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        return await _context.WaitlistEntries
            .Include(w => w.ClassSession)
                .ThenInclude(cs => cs.GymClass)
                    .ThenInclude(gc => gc.Branch)
            .Include(w => w.ClassSession)
                .ThenInclude(cs => cs.Trainer)
                    .ThenInclude(t => t.User)
            .Where(w => w.MemberId == memberId)
            .OrderByDescending(w => w.RegisteredAt)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsMemberInWaitlistAsync(Guid memberId, Guid sessionId, CancellationToken cancellationToken = default)
    {
        return await _context.WaitlistEntries
            .AnyAsync(w => w.MemberId == memberId
                        && w.ClassSessionId == sessionId
                        && w.Status == "WAITING", cancellationToken);
    }

    public async Task<int> GetWaitlistPositionAsync(Guid sessionId, int priorityLevel, DateTime registeredAt, CancellationToken cancellationToken = default)
    {
        // Tính vị trí trong hàng chờ:
        // Đứng trước là người có PriorityLevel cao hơn HOẶC cùng PriorityLevel nhưng đăng ký sớm hơn (RegisteredAt <=)
        return await _context.WaitlistEntries
            .Where(w => w.ClassSessionId == sessionId
                     && w.Status == "WAITING"
                     && (w.PriorityLevel > priorityLevel || (w.PriorityLevel == priorityLevel && w.RegisteredAt <= registeredAt)))
            .CountAsync(cancellationToken);
    }
}
