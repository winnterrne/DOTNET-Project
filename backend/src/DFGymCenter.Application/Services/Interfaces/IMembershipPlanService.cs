using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IMembershipPlanService
{
    Task<List<MembershipPlanDto>> GetAllAsync(CancellationToken ct = default);
    Task<MembershipPlanDto> CreateAsync(CreatePlanDto dto, CancellationToken ct = default);
    Task<MembershipPlanDto> UpdateAsync(Guid id, UpdatePlanDto dto, CancellationToken ct = default);
}
