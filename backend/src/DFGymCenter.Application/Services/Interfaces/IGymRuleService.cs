using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IGymRuleService
{
    Task<List<GymRuleDto>> GetRulesAsync(Guid? branchId = null, bool includeInactive = false, CancellationToken ct = default);
    Task<GymRuleDto> CreateAsync(Guid? createdByUserId, CreateGymRuleDto dto, CancellationToken ct = default);
    Task<GymRuleDto> UpdateAsync(Guid id, UpdateGymRuleDto dto, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
