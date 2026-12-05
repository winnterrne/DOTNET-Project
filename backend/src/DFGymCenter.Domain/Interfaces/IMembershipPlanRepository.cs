using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IMembershipPlanRepository : IGenericRepository<MembershipPlan>
{
    Task<List<MembershipPlan>> GetAllWithBranchesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<MembershipPlan>> GetAllWithBranchesAsync(string? planType, CancellationToken cancellationToken = default);
    Task<MembershipPlan?> GetByIdWithBranchesAsync(Guid id, CancellationToken ct = default);
    Task<MembershipPlan?> GetByIdWithBranchesAsync(Guid id, bool asNoTracking, CancellationToken cancellationToken = default);
    Task<MembershipPlan?> GetByIdWithMembershipsAndBranchesAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddPlanBranchAsync(PlanBranch planBranch, CancellationToken cancellationToken = default);
    void RemovePlanBranches(IEnumerable<PlanBranch> planBranches);
}
