using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IStaffRepository : IGenericRepository<Staff>
{
    Task<Staff?> GetByUserIdWithBranchAsync(Guid userId, CancellationToken ct = default);
    Task<Staff?> GetByUserIdWithUserAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> GetStaffUserIdsByBranchIdAsync(Guid branchId, CancellationToken ct = default);
}
