using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IStaffRepository : IGenericRepository<Staff>
{
    Task<Staff?> GetByUserIdWithBranchAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Staff?> GetByUserIdWithUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetStaffUserIdsByBranchIdAsync(Guid branchId, CancellationToken cancellationToken = default);
}
