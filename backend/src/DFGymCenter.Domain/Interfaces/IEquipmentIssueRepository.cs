using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IEquipmentIssueRepository : IGenericRepository<EquipmentIssue>
{
    Task<IReadOnlyList<EquipmentIssue>> GetReportsWithDetailsAsync(
        Guid? equipmentId = null,
        Guid? branchId = null,
        CancellationToken cancellationToken = default);
    Task<EquipmentIssue?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddLogAsync(EquipmentIssueLog log, CancellationToken cancellationToken = default);
    Task<int> CountOpenByBranchAsync(Guid branchId, CancellationToken cancellationToken = default);
    Task<bool> HasActiveIssuesAsync(Guid equipmentId, Guid? excludeIssueId = null, CancellationToken cancellationToken = default);
    Task<bool> AnyByEquipmentIdAsync(Guid equipmentId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EquipmentIssue>> GetActiveByEquipmentIdAsync(Guid equipmentId, CancellationToken cancellationToken = default);
}
