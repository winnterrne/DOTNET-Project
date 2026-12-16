using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface ITrainerService
{
    /// <summary>Lấy danh sách huấn luyện viên (hỗ trợ lọc theo chi nhánh).</summary>
    Task<IEnumerable<TrainerDto>> GetAllTrainersAsync(Guid? branchId = null, bool includeContact = false, CancellationToken cancellationToken = default);
    /// <summary>Xem hồ sơ chi tiết của một huấn luyện viên theo mã.</summary>
    Task<TrainerDto?> GetTrainerByIdAsync(Guid id, bool includeContact = false, CancellationToken cancellationToken = default);
    /// <summary>Lấy hồ sơ chuyên môn của huấn luyện viên đang đăng nhập.</summary>
    Task<TrainerDto?> GetCurrentTrainerProfileAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Cập nhật hồ sơ chuyên môn và chứng chỉ của huấn luyện viên.</summary>
    Task<TrainerDto> UpdateTrainerProfileAsync(Guid userId, UpdateTrainerProfileRequest request, CancellationToken cancellationToken = default);

    /// <summary>Lấy danh sách khung giờ rảnh PT của một huấn luyện viên.</summary>
    Task<IEnumerable<TrainerAvailabilityDto>> GetTrainerAvailabilityAsync(Guid trainerId, DateTime? from = null, DateTime? to = null, CancellationToken cancellationToken = default);
    /// <summary>Mở mới khung giờ rảnh PT kèm kiểm tra các quy tắc hợp lệ và chống trùng lớp.</summary>
    Task<TrainerAvailabilityDto> AddAvailabilityAsync(Guid userId, AvailabilityRequest request, CancellationToken cancellationToken = default);
    /// <summary>Xóa khung giờ rảnh PT chưa có người đặt.</summary>
    Task DeleteAvailabilityAsync(Guid userId, Guid availabilityId, CancellationToken cancellationToken = default);

    /// <summary>Lấy thời khóa biểu dạy tổng hợp (lớp nhóm và PT) của huấn luyện viên.</summary>
    Task<IEnumerable<TrainerScheduleItemDto>> GetMyScheduleAsync(Guid userId, DateTime? from = null, DateTime? to = null, CancellationToken cancellationToken = default);
}
