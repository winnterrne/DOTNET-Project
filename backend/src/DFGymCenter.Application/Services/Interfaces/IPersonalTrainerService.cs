using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IPersonalTrainerService
{
    /// <summary>Kiểm tra số dư buổi PT 1-kèm-1 khả dụng của hội viên.</summary>
    Task<PtBalanceDto> GetPtBalanceAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Đặt lịch tập PT 1-kèm-1 theo khung giờ rảnh của huấn luyện viên.</summary>
    Task<PtBookingDto> BookPtSessionAsync(Guid userId, BookPtRequest request, CancellationToken cancellationToken = default);
    /// <summary>Lấy danh sách lịch hẹn PT của hội viên.</summary>
    Task<IEnumerable<PtBookingDto>> GetMyPtBookingsAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Hủy lịch hẹn PT bởi hội viên và hoàn buổi nếu còn trong hạn.</summary>
    Task<CancelBookingResultDto> CancelPtBookingAsync(Guid userId, Guid bookingId, string? reason, CancellationToken cancellationToken = default);

    /// <summary>Lấy danh sách yêu cầu và lịch hẹn PT của huấn luyện viên.</summary>
    Task<IEnumerable<TrainerPtRequestItemDto>> GetTrainerPtRequestsAsync(Guid trainerUserId, CancellationToken cancellationToken = default);
    /// <summary>Huấn luyện viên xác nhận hoặc từ chối yêu cầu đặt lịch PT 1-kèm-1.</summary>
    Task RespondPtRequestAsync(Guid trainerUserId, Guid bookingId, bool accept, string? reason, CancellationToken cancellationToken = default);
    /// <summary>Đánh dấu hoàn thành buổi PT (Có mặt hoặc Vắng mặt).</summary>
    Task CompletePtSessionAsync(Guid trainerUserId, Guid bookingId, bool attended, CancellationToken cancellationToken = default);
    /// <summary>Huấn luyện viên hủy ca PT đã xác nhận và hoàn buổi cho hội viên.</summary>
    Task CancelPtByTrainerAsync(Guid trainerUserId, Guid bookingId, string reason, CancellationToken cancellationToken = default);
    /// <summary>Tự động hủy các yêu cầu PT chờ duyệt quá thời hạn cấu hình.</summary>
    Task<int> ProcessPendingPtTimeoutsAsync(CancellationToken cancellationToken = default);
}
