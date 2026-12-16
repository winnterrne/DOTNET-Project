using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IGymRuleService
{
    /// <summary>Lấy danh sách nội quy phòng tập theo chi nhánh.</summary>
    Task<List<GymRuleDto>> GetRulesAsync(Guid? branchId = null, bool includeInactive = false, CancellationToken ct = default);
    /// <summary>Tạo mới nội quy phòng tập và tự động thông báo đúng phạm vi chi nhánh.</summary>
    Task<GymRuleDto> CreateAsync(Guid? createdByUserId, CreateGymRuleDto dto, CancellationToken ct = default);
    /// <summary>Cập nhật nội quy phòng tập.</summary>
    Task<GymRuleDto> UpdateAsync(Guid id, UpdateGymRuleDto dto, CancellationToken ct = default);
    /// <summary>Xóa nội quy phòng tập theo mã.</summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
