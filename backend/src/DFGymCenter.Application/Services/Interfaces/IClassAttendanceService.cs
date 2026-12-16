using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IClassAttendanceService
{
    /// <summary>Lấy danh sách các buổi lớp nhóm được phân công cho HLV.</summary>
    Task<IReadOnlyList<ClassSessionDto>> GetTrainerSessionsAsync(
        Guid currentUserId,
        string? filter = null,
        CancellationToken cancellationToken = default);

    /// <summary>Xem chi tiết buổi học kèm danh sách học viên và trạng thái check-in.</summary>
    Task<ClassSessionDetailDto> GetSessionDetailAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default);

    /// <summary>Xác nhận điểm danh Có mặt / Vắng mặt cho các học viên trong buổi học.</summary>
    Task<ConfirmAttendanceResultDto> ConfirmAttendanceAsync(
        Guid sessionId,
        Guid currentUserId,
        string currentRole,
        ConfirmAttendanceRequest request,
        CancellationToken cancellationToken = default);
}
