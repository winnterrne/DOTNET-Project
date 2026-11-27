using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IMembershipPlanRepository : IGenericRepository<MembershipPlan>
{
    Task<List<MembershipPlan>> GetAllWithBranchesAsync(CancellationToken ct = default);
    Task<MembershipPlan?> GetByIdWithBranchesAsync(Guid id, CancellationToken ct = default);
}
