using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IFreezeRequestService
{
    /// <summary>Lấy danh sách yêu cầu bảo lưu gói tập của hội viên.</summary>
    Task<IReadOnlyList<FreezeRequestDto>> GetMyFreezeRequestsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>Lấy danh sách yêu cầu bảo lưu theo chi nhánh và trạng thái để xét duyệt.</summary>
    Task<IReadOnlyList<FreezeRequestDto>> GetAllFreezeRequestsAsync(
        Guid operatorUserId,
        string? operatorRole,
        string? status = null,
        Guid? branchId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Gửi yêu cầu tạm ngưng gói tập kiểm tra hạn mức bảo lưu.</summary>
    Task<FreezeRequestDto> CreateFreezeRequestAsync(
        Guid userId,
        CreateFreezeRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Xét duyệt hoặc từ chối bảo lưu (duyệt sẽ cộng bù hạn gói, hủy lịch trùng và hoàn buổi).</summary>
    Task<FreezeRequestDto> HandleFreezeRequestAsync(
        Guid staffUserId,
        string? operatorRole,
        Guid freezeRequestId,
        HandleFreezeRequest request,
        CancellationToken cancellationToken = default);
}
