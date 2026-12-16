using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IMembershipPlanService
{
    /// <summary>Lấy danh sách tất cả gói tập hiện có.</summary>
    Task<List<MembershipPlanDto>> GetAllAsync(CancellationToken ct = default);
    /// <summary>Lấy danh sách gói tập lọc theo loại gói (Hội viên hoặc PT).</summary>
    Task<IReadOnlyList<MembershipPlanDto>> GetAllPlansAsync(string? planType = null, CancellationToken cancellationToken = default);
    /// <summary>Xem chi tiết thông tin một gói tập theo mã.</summary>
    Task<MembershipPlanDto?> GetPlanByIdAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>Tạo mới gói tập.</summary>
    Task<MembershipPlanDto> CreateAsync(CreatePlanDto dto, CancellationToken ct = default);
    /// <summary>Cập nhật thông tin gói tập.</summary>
    Task<MembershipPlanDto> UpdateAsync(Guid id, UpdatePlanDto dto, CancellationToken ct = default);
    /// <summary>Tạo mới gói hội viên hoặc gói PT kèm phạm vi chi nhánh.</summary>
    Task<MembershipPlanDto> CreatePlanAsync(CreateUpdateMembershipPlanRequest request, CancellationToken cancellationToken = default);
    /// <summary>Cập nhật gói hội viên / gói PT và danh sách chi nhánh áp dụng.</summary>
    Task<MembershipPlanDto> UpdatePlanAsync(Guid id, CreateUpdateMembershipPlanRequest request, CancellationToken cancellationToken = default);
    /// <summary>Xóa hoặc ngừng kích hoạt gói tập đã có người đăng ký.</summary>
    Task DeletePlanAsync(Guid id, CancellationToken cancellationToken = default);
}
