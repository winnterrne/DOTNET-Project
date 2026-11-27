using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class WaitlistEntryRepository : GenericRepository<WaitlistEntry>, IWaitlistEntryRepository
{
    public WaitlistEntryRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<WaitlistEntry>> GetWaitingBySessionOrderedAsync(
        Guid classSessionId,
        CancellationToken cancellationToken = default)
    {
        return await _context.WaitlistEntries
            .Include(w => w.Member)
                .ThenInclude(m => m.User)
            .Include(w => w.Member)
                .ThenInclude(m => m.Memberships)
                    .ThenInclude(ms => ms.Plan)
            .Where(w => w.ClassSessionId == classSessionId && w.Status == "WAITING")
            .OrderByDescending(w => w.PriorityLevel)
            .ThenBy(w => w.RegisteredAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<WaitlistEntry?> GetActiveEntryAsync(
        Guid classSessionId,
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return await _context.WaitlistEntries
            .FirstOrDefaultAsync(
                w => w.ClassSessionId == classSessionId && w.MemberId == memberId && w.Status == "WAITING",
                cancellationToken);
    }

    public async Task<IReadOnlyList<WaitlistEntry>> GetByMemberIdWithDetailsAsync(
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return await _context.WaitlistEntries
            .AsNoTrackingWithIdentityResolution()
            .Include(w => w.Member)
                .ThenInclude(m => m.User)
            .Include(w => w.Member)
                .ThenInclude(m => m.Memberships)
                    .ThenInclude(ms => ms.Plan)
            .Include(w => w.ClassSession)
                .ThenInclude(cs => cs.GymClass)
                    .ThenInclude(gc => gc.Branch)
            .Include(w => w.ClassSession)
                .ThenInclude(cs => cs.Trainer)
                    .ThenInclude(t => t.User)
            .Include(w => w.ClassSession)
                .ThenInclude(cs => cs.WaitlistEntries.Where(x => x.Status == "WAITING"))
            .Where(w => w.MemberId == memberId)
            .OrderByDescending(w => w.RegisteredAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WaitlistEntry>> GetWaitingByMemberIdsWithSessionAsync(
        IEnumerable<Guid> memberIds,
        bool asNoTracking = false,
        CancellationToken cancellationToken = default)
    {
        var idList = memberIds.Distinct().ToList();
        if (idList.Count == 0)
            return Array.Empty<WaitlistEntry>();

        var query = _context.WaitlistEntries
            .Include(w => w.ClassSession)
            .Where(w => idList.Contains(w.MemberId) && w.Status == "WAITING");

        if (asNoTracking)
            query = query.AsNoTrackingWithIdentityResolution();

        return await query.ToListAsync(cancellationToken);
    }
}
