using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface ICheckinService
{
    // OOAD Kiosk & Receptionist Operations
    Task<CheckinOperationResultDto> CheckInByCardAsync(CardCheckinRequest request, CancellationToken cancellationToken = default);
    Task<CheckinOperationResultDto> CheckInManualAsync(ManualCheckinRequest request, Guid staffUserId, CancellationToken cancellationToken = default);
    Task<CheckinOperationResultDto> CheckOutByCardAsync(CardCheckoutRequest request, CancellationToken cancellationToken = default);
    Task<CheckinOperationResultDto> CheckOutByIdAsync(Guid checkinId, Guid? staffUserId = null, CancellationToken cancellationToken = default);
    Task<CheckinOperationResultDto> CheckOutManualAsync(ManualCheckoutRequest request, Guid? staffUserId = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CheckinDto>> GetActiveCheckinsAsync(Guid? branchId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CheckinDto>> GetHistoryAsync(
        Guid? branchId,
        string? method,
        DateTime? date,
        string? search,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        Guid? staffUserId = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CheckinDto>> GetMyHistoryAsync(Guid currentUserId, CancellationToken cancellationToken = default);
    Task<StaffDashboardDto> GetStaffDashboardAsync(Guid staffUserId, Guid? overrideBranchId = null, CancellationToken cancellationToken = default);
    Task<int> AutoCheckoutExpiredSessionsAsync(CancellationToken cancellationToken = default);

    // DOTNET legacy compatibility endpoints
    Task<CheckinDto> ScanAsync(CheckinScanRequest request, CancellationToken cancellationToken = default);
    Task<CheckinDto> ManualAsync(ManualCheckinRequest request, Guid currentUserId, string currentUserRole, CancellationToken cancellationToken = default);
    Task<int> GetOccupancyAsync(Guid branchId, CancellationToken cancellationToken = default);
}
