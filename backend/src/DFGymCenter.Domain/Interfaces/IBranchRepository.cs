using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IBranchRepository : IGenericRepository<Branch>
{
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetExistingIdsAsync(IEnumerable<Guid> branchIds, CancellationToken cancellationToken = default);
    Task<Branch?> GetFirstOrderedByNameAsync(CancellationToken cancellationToken = default);
}
