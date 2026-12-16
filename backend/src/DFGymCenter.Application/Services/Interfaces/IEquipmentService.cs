using DFGymCenter.Application.DTOs.Equipment;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IEquipmentService
{
    /// <summary>Lấy danh sách thiết bị theo chi nhánh.</summary>
    Task<IEnumerable<EquipmentDto>> GetAllAsync(Guid? branchId, Guid? userId = null, string? userRole = null, CancellationToken ct = default);
    /// <summary>Xem chi tiết một thiết bị theo mã.</summary>
    Task<EquipmentDto?> GetByIdAsync(Guid id, Guid? userId = null, string? userRole = null, CancellationToken ct = default);
    /// <summary>Thêm mới thiết bị tập luyện.</summary>
    Task<EquipmentDto> CreateAsync(CreateEquipmentDto dto, CancellationToken ct = default);
    /// <summary>Cập nhật thông tin thiết bị.</summary>
    Task<EquipmentDto?> UpdateAsync(Guid id, UpdateEquipmentDto dto, Guid userId, string userRole, CancellationToken ct = default);
    /// <summary>Xóa hoặc ngừng sử dụng thiết bị đã có lịch sử sự cố.</summary>
    Task<bool> DeleteAsync(Guid id, Guid userId, string userRole, CancellationToken ct = default);
    /// <summary>Đổi trạng thái vận hành của thiết bị theo luồng hợp lệ.</summary>
    Task<EquipmentDto?> UpdateStatusAsync(Guid id, string status, Guid userId, string userRole, CancellationToken ct = default);

    /// <summary>Lấy danh sách phiếu phản ánh sự cố thiết bị.</summary>
    Task<IEnumerable<EquipmentReportDto>> GetReportsAsync(Guid? equipmentId, Guid? branchId, Guid? userId = null, string? userRole = null, CancellationToken ct = default);
    /// <summary>Tạo phiếu báo hỏng thiết bị và ghi nhận nhật ký ban đầu.</summary>
    Task<EquipmentReportDto> CreateReportAsync(Guid userId, string userRole, CreateEquipmentReportDto dto, CancellationToken ct = default);
    /// <summary>Cập nhật trạng thái xử lý phiếu sự cố và lưu nhật ký khắc phục.</summary>
    Task<EquipmentReportDto?> UpdateReportStatusAsync(Guid reportId, Guid userId, string userRole, UpdateReportStatusDto dto, CancellationToken ct = default);
}
