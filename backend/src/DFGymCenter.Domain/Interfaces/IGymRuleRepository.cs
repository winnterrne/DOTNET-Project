using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IGymRuleRepository : IGenericRepository<GymRule>
{
    Task<List<GymRule>> GetRulesAsync(Guid? branchId = null, bool includeInactive = false, CancellationToken ct = default);
    Task<GymRule?> GetByIdWithBranchAsync(Guid id, CancellationToken ct = default);
}
