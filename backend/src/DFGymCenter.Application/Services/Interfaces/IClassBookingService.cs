using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IClassBookingService
{
    Task<BookingResultDto> BookClassAsync(ClassBookingRequest request, Guid currentUserId, CancellationToken cancellationToken = default);
    Task<CancelBookingResultDto> CancelBookingAsync(Guid bookingId, Guid currentUserId, string? reason = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MyScheduleItemDto>> GetMySchedulesAsync(Guid currentUserId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
}
