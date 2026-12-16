using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface ICheckinService
{
    /// <summary>Xử lý check-in bằng mã thẻ hoặc QR code.</summary>
    Task<CheckinOperationResultDto> CheckInByCardAsync(CardCheckinRequest request, CancellationToken cancellationToken = default);
    /// <summary>Xử lý check-in thủ công cho hội viên tại quầy Lễ tân.</summary>
    Task<CheckinOperationResultDto> CheckInManualAsync(ManualCheckinRequest request, Guid staffUserId, CancellationToken cancellationToken = default);
    /// <summary>Xử lý check-out bằng mã thẻ hoặc QR code.</summary>
    Task<CheckinOperationResultDto> CheckOutByCardAsync(CardCheckoutRequest request, CancellationToken cancellationToken = default);
    /// <summary>Check-out theo mã lượt check-in đang mở.</summary>
    Task<CheckinOperationResultDto> CheckOutByIdAsync(Guid checkinId, Guid staffUserId, CancellationToken cancellationToken = default);
    /// <summary>Xử lý check-out thủ công tại quầy Lễ tân.</summary>
    Task<CheckinOperationResultDto> CheckOutManualAsync(ManualCheckoutRequest request, Guid staffUserId, CancellationToken cancellationToken = default);

    /// <summary>Lấy danh sách hội viên đang có mặt tại phòng tập.</summary>
    Task<IReadOnlyList<CheckinDto>> GetActiveCheckinsAsync(Guid? branchId, bool includeSensitive = false, CancellationToken cancellationToken = default);
    /// <summary>Tra cứu lịch sử ra/vào chi nhánh theo các tiêu chí lọc.</summary>
    Task<IReadOnlyList<CheckinDto>> GetHistoryAsync(
        Guid staffUserId,
        Guid? branchId,
        string? method,
        DateTime? date,
        DateTime? fromDate,
        DateTime? toDate,
        string? search,
        CancellationToken cancellationToken = default);
    /// <summary>Xem lịch sử check-in/check-out của hội viên hiện tại.</summary>
    Task<IReadOnlyList<CheckinDto>> GetMyHistoryAsync(Guid currentUserId, CancellationToken cancellationToken = default);
    /// <summary>Tổng hợp số liệu vận hành quầy Lễ tân theo chi nhánh.</summary>
    Task<StaffDashboardDto> GetStaffDashboardAsync(Guid staffUserId, Guid? overrideBranchId = null, CancellationToken cancellationToken = default);
    /// <summary>Tự động check-out các lượt tập đã vượt quá giờ đóng cửa chi nhánh.</summary>
    Task<int> AutoCheckoutExpiredSessionsAsync(CancellationToken cancellationToken = default);

    /// <summary>Quét thẻ tự động nhận diện check-in hoặc check-out.</summary>
    Task<CheckinDto> ScanAsync(CheckinScanRequest request, CancellationToken cancellationToken = default);
    /// <summary>Ghi nhận lượt check-in/out thủ công.</summary>
    Task<CheckinDto> ManualAsync(ManualCheckinRequest request, Guid currentUserId, string currentUserRole, CancellationToken cancellationToken = default);
    /// <summary>Đếm số lượng hội viên đang có mặt tại chi nhánh.</summary>
    Task<int> GetOccupancyAsync(Guid branchId, CancellationToken cancellationToken = default);
}
