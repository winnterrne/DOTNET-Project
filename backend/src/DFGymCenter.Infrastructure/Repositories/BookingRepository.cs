using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class BookingRepository : GenericRepository<Booking>, IBookingRepository
{
    public BookingRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<Booking?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Bookings
            .Include(b => b.Member)
                .ThenInclude(m => m.User)
            .Include(b => b.Membership)
                .ThenInclude(ms => ms.Plan)
            .Include(b => b.ClassSession)
                .ThenInclude(cs => cs!.GymClass)
                    .ThenInclude(gc => gc.Branch)
            .Include(b => b.ClassSession)
                .ThenInclude(cs => cs!.Trainer)
                    .ThenInclude(t => t.User)
            .Include(b => b.Availability)
                .ThenInclude(a => a!.Trainer)
                    .ThenInclude(t => t.User)
            .Include(b => b.Availability)
                .ThenInclude(a => a!.Trainer)
                    .ThenInclude(t => t.Branch)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Booking>> GetByMemberIdWithDetailsAsync(Guid memberId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.Bookings
            .Include(b => b.Member)
                .ThenInclude(m => m.User)
            .Include(b => b.Membership)
                .ThenInclude(ms => ms.Plan)
            .Include(b => b.ClassSession)
                .ThenInclude(cs => cs!.GymClass)
                    .ThenInclude(gc => gc.Branch)
            .Include(b => b.ClassSession)
                .ThenInclude(cs => cs!.Trainer)
                    .ThenInclude(t => t.User)
            .Include(b => b.Availability)
                .ThenInclude(a => a!.Trainer)
                    .ThenInclude(t => t.User)
            .Include(b => b.Availability)
                .ThenInclude(a => a!.Trainer)
                    .ThenInclude(t => t.Branch)
            .Where(b => b.MemberId == memberId)
            .AsNoTracking();

        if (fromDate.HasValue)
        {
            query = query.Where(b => (b.ClassSession != null && b.ClassSession.StartAt >= fromDate.Value)
                                  || (b.Availability != null && b.Availability.StartAt >= fromDate.Value));
        }

        if (toDate.HasValue)
        {
            query = query.Where(b => (b.ClassSession != null && b.ClassSession.StartAt <= toDate.Value)
                                  || (b.Availability != null && b.Availability.StartAt <= toDate.Value));
        }

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<int> CountConfirmedBySessionAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        return await _context.Bookings
            .Where(b => b.ClassSessionId == sessionId && b.Status == BookingStatus.Confirmed)
            .CountAsync(cancellationToken);
    }

    public async Task<int> CountConfirmedBookingsInMonthAsync(Guid memberId, int year, int month, CancellationToken cancellationToken = default)
    {
        var startOfMonth = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var endOfMonth = startOfMonth.AddMonths(1);

        return await _context.Bookings
            .Where(b => b.MemberId == memberId
                     && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Attended)
                     && ((b.ClassSession != null && b.ClassSession.StartAt >= startOfMonth && b.ClassSession.StartAt < endOfMonth)
                      || (b.Availability != null && b.Availability.StartAt >= startOfMonth && b.Availability.StartAt < endOfMonth)))
            .CountAsync(cancellationToken);
    }

    public async Task<bool> HasActiveBookingForSessionAsync(Guid memberId, Guid sessionId, CancellationToken cancellationToken = default)
    {
        return await _context.Bookings
            .AnyAsync(b => b.MemberId == memberId
                        && b.ClassSessionId == sessionId
                        && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending), cancellationToken);
    }
}
