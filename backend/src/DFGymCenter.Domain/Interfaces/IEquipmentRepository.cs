using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IEquipmentRepository : IGenericRepository<Equipment>
{
    Task<IReadOnlyList<Equipment>> GetAllByBranchAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default);
}
