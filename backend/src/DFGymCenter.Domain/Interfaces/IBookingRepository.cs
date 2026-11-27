using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IBookingRepository : IGenericRepository<Booking>
{
    Task<Booking?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Booking>> GetByMemberIdWithDetailsAsync(Guid memberId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<int> CountConfirmedBySessionAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<int> CountConfirmedBookingsInMonthAsync(Guid memberId, int year, int month, CancellationToken cancellationToken = default);
    Task<bool> HasActiveBookingForSessionAsync(Guid memberId, Guid sessionId, CancellationToken cancellationToken = default);
}
