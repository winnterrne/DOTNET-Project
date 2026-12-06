using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IClassBookingService
{
    // OOAD endpoints
    Task<RegisterClassResponseDto> RegisterClassSessionAsync(
        Guid classSessionId,
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task<CancelBookingResultDto> CancelClassBookingAsync(
        Guid bookingId,
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task CancelWaitlistEntryAsync(
        Guid waitlistEntryId,
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task<int> ProcessWaitlistCutoffAsync(
        CancellationToken cancellationToken = default);

    Task<MyScheduleSummaryDto> GetMyScheduleAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BookingDto>> GetMyClassBookingsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task<BookingReviewDto> SubmitBookingReviewAsync(
        Guid bookingId,
        Guid currentUserId,
        CreateBookingReviewRequest request,
        CancellationToken cancellationToken = default);

    // DOTNET legacy compatibility endpoints
    Task<BookingResultDto> BookClassAsync(ClassBookingRequest request, Guid currentUserId, string callerRole = "MEMBER", CancellationToken cancellationToken = default);
    Task<CancelBookingResultDto> CancelBookingAsync(Guid bookingId, Guid currentUserId, string? reason = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MyScheduleItemDto>> GetMySchedulesAsync(Guid currentUserId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
}
