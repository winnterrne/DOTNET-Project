using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;

namespace DFGymCenter.Domain.Interfaces;

public interface IBookingRepository : IGenericRepository<Booking>
{
    Task<Booking?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Booking>> GetByMemberIdWithDetailsAsync(
        Guid memberId,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Booking>> GetByMemberIdWithDetailsAsync(
        Guid memberId,
        BookingType? type,
        CancellationToken cancellationToken = default);
    Task<int> CountConfirmedBySessionAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<int> CountConfirmedBookingsInMonthAsync(Guid memberId, int year, int month, CancellationToken cancellationToken = default);
    Task<bool> HasActiveBookingForSessionAsync(Guid memberId, Guid sessionId, CancellationToken cancellationToken = default);

    Task<Booking?> FindEligibleBookingForCheckinAsync(
        Guid memberId,
        Guid branchId,
        DateTime checkInUtc,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Booking>> GetByClassSessionIdWithDetailsAsync(
        Guid classSessionId,
        CancellationToken cancellationToken = default);
    Task<bool> HasActiveClassBookingAsync(
        Guid memberId,
        Guid classSessionId,
        CancellationToken cancellationToken = default);
    Task<bool> HasTimeConflictAsync(
        Guid memberId,
        DateTime startAtUtc,
        DateTime endAtUtc,
        Guid? excludeBookingId = null,
        CancellationToken cancellationToken = default);
    Task<int> CountMonthlyClassBookingsUsedAsync(
        Guid memberId,
        int year,
        int month,
        Guid? membershipId = null,
        CancellationToken cancellationToken = default);
    Task<int> CountConfirmedSeatsAsync(
        Guid classSessionId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Booking>> GetActiveByMemberIdsWithDetailsAsync(
        IEnumerable<Guid> memberIds,
        bool asNoTracking = false,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Booking>> GetPtBookingsByMemberIdAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Booking>> GetPtBookingsByTrainerIdAsync(
        Guid trainerId,
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken cancellationToken = default);
    Task<Booking?> GetByIdAndMemberIdWithPtDetailsAsync(
        Guid bookingId,
        Guid memberId,
        CancellationToken cancellationToken = default);
    Task<Booking?> GetByIdAndTrainerIdWithPtDetailsAsync(
        Guid bookingId,
        Guid trainerId,
        CancellationToken cancellationToken = default);
    Task<bool> HasPtTimeConflictAsync(
        Guid memberId,
        DateTime startAtUtc,
        DateTime endAtUtc,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Booking>> GetAllPtBookingsWithAvailabilityAsync(
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Booking>> GetPendingPtBookingsPastTimeoutAsync(
        DateTime startThresholdUtc,
        CancellationToken cancellationToken = default);
    Task<bool> HasAnyByAvailabilityIdAsync(
        Guid availabilityId,
        CancellationToken cancellationToken = default);
    Task<bool> HasActiveByAvailabilityIdAsync(
        Guid availabilityId,
        CancellationToken cancellationToken = default);
}
