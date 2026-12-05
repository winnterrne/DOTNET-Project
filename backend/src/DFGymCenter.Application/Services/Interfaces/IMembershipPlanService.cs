using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IMembershipPlanService
{
    Task<List<MembershipPlanDto>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<MembershipPlanDto>> GetAllPlansAsync(string? planType = null, CancellationToken cancellationToken = default);
    Task<MembershipPlanDto?> GetPlanByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<MembershipPlanDto> CreateAsync(CreatePlanDto dto, CancellationToken ct = default);
    Task<MembershipPlanDto> UpdateAsync(Guid id, UpdatePlanDto dto, CancellationToken ct = default);
    Task<MembershipPlanDto> CreatePlanAsync(CreateUpdateMembershipPlanRequest request, CancellationToken cancellationToken = default);
    Task<MembershipPlanDto> UpdatePlanAsync(Guid id, CreateUpdateMembershipPlanRequest request, CancellationToken cancellationToken = default);
    Task DeletePlanAsync(Guid id, CancellationToken cancellationToken = default);
}
