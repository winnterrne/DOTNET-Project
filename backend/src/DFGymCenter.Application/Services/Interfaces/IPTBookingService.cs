namespace DFGymCenter.Application.Services.Interfaces;

public interface IPTBookingService
{
    Task CancelPTBookingAsync(Guid bookingId, Guid currentUserId, string? reason = null, CancellationToken cancellationToken = default);
}
