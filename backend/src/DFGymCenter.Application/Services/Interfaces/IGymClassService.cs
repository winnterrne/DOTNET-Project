using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IGymClassService
{
    /// <summary>Lấy danh sách lớp học nhóm theo chi nhánh.</summary>
    Task<IReadOnlyList<ClassDto>> GetAllClassesAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    /// <summary>Xem thông tin cơ bản một lớp học nhóm theo mã.</summary>
    Task<ClassDto> GetClassByIdAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>Tạo lớp học nhóm định kỳ kèm kiểm tra chi nhánh, phòng và HLV.</summary>
    Task<ClassDto> CreateClassAsync(CreateClassRequest request, CancellationToken cancellationToken = default);
    /// <summary>Cập nhật thông tin lớp học nhóm.</summary>
    Task<ClassDto> UpdateClassAsync(Guid id, UpdateClassRequest request, CancellationToken cancellationToken = default);
    /// <summary>Sinh tự động các buổi học tuần cho lớp theo tham số cấu hình.</summary>
    Task<GenerateSessionsResultDto> GenerateSessionsAsync(Guid classId, CancellationToken cancellationToken = default);
    /// <summary>Lấy danh sách buổi học của một lớp trong khoảng ngày.</summary>
    Task<IReadOnlyList<SessionDto>> GetClassSessionsAsync(Guid classId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    /// <summary>Tìm kiếm danh sách buổi học theo lớp, chi nhánh, HLV và thời gian.</summary>
    Task<IReadOnlyList<SessionDto>> GetAllSessionsAsync(Guid? classId = null, Guid? branchId = null, Guid? trainerId = null, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    /// <summary>Cập nhật thông tin hoặc hủy một buổi học cụ thể.</summary>
    Task<SessionDto> UpdateSessionAsync(Guid sessionId, UpdateSessionRequest request, CancellationToken cancellationToken = default);

    /// <summary>Lấy danh sách chi tiết lớp học nhóm kèm chi nhánh, HLV và số buổi sắp tới.</summary>
    Task<IReadOnlyList<GymClassDetailDto>> GetAllClassDetailsAsync(
        Guid? branchId = null,
        Guid? trainerId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Xem thông tin chi tiết một lớp học nhóm.</summary>
    Task<GymClassDetailDto> GetClassDetailByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>Tạo lớp học nhóm mới kèm kiểm tra trùng phòng và lịch HLV.</summary>
    Task<GymClassDetailDto> CreateGymClassAsync(
        CreateGymClassRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Cập nhật lớp học nhóm và đồng bộ các buổi học chưa diễn ra.</summary>
    Task<GymClassDetailDto> UpdateGymClassAsync(
        Guid id,
        UpdateGymClassRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Xóa lớp học nhóm và hủy các buổi học tương lai.</summary>
    Task DeleteClassAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>Sinh bổ sung các buổi học trong N tuần tiếp theo cho lớp học.</summary>
    Task<IReadOnlyList<ClassSessionDto>> GenerateSessionsAsync(
        Guid classId,
        GenerateSessionsRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Lấy danh sách buổi học theo chi nhánh, lớp, HLV, khoảng ngày và trạng thái.</summary>
    Task<IReadOnlyList<ClassSessionDto>> GetSessionsAsync(
        Guid? branchId = null,
        Guid? classId = null,
        Guid? trainerId = null,
        DateTime? from = null,
        DateTime? to = null,
        string? status = null,
        Guid? currentUserId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Xem chi tiết một buổi học gồm sĩ số, danh sách học viên và hàng chờ.</summary>
    Task<ClassSessionDetailDto> GetSessionDetailAsync(
        Guid sessionId,
        Guid? currentUserId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Dời ngày/giờ, đổi phòng hoặc đổi HLV cho buổi học (chống trùng lịch).</summary>
    Task<ClassSessionDto> RescheduleSessionAsync(
        Guid sessionId,
        RescheduleSessionRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Hủy buổi học nhóm, hoàn lượt đặt và thông báo tới HLV cùng học viên.</summary>
    Task<ClassSessionDto> CancelSessionAsync(
        Guid sessionId,
        CancelSessionRequest request,
        CancellationToken cancellationToken = default);
}
