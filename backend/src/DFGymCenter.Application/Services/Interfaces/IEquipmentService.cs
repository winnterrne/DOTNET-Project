using DFGymCenter.Application.DTOs.Equipment;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IEquipmentService
{
    Task<IEnumerable<EquipmentDto>> GetAllAsync(Guid? branchId, Guid? userId = null, string? userRole = null, CancellationToken ct = default);
    Task<EquipmentDto?> GetByIdAsync(Guid id, Guid? userId = null, string? userRole = null, CancellationToken ct = default);
    Task<EquipmentDto> CreateAsync(CreateEquipmentDto dto, CancellationToken ct = default);
    Task<EquipmentDto?> UpdateAsync(Guid id, UpdateEquipmentDto dto, Guid userId, string userRole, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, Guid userId, string userRole, CancellationToken ct = default);
    Task<EquipmentDto?> UpdateStatusAsync(Guid id, string status, Guid userId, string userRole, CancellationToken ct = default);

    Task<IEnumerable<EquipmentReportDto>> GetReportsAsync(Guid? equipmentId, Guid? branchId, Guid? userId = null, string? userRole = null, CancellationToken ct = default);
    Task<EquipmentReportDto> CreateReportAsync(Guid userId, string userRole, CreateEquipmentReportDto dto, CancellationToken ct = default);
    Task<EquipmentReportDto?> UpdateReportStatusAsync(Guid reportId, Guid userId, string userRole, UpdateReportStatusDto dto, CancellationToken ct = default);
}
