using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IPTBookingService
{
    /// <summary>Hủy đặt lịch PT 1-kèm-1, mở lại khung giờ rảnh và hoàn buổi đúng hạn.</summary>
    Task<CancelBookingResultDto> CancelPTBookingAsync(Guid bookingId, Guid currentUserId, string? reason = null, CancellationToken cancellationToken = default);
}
