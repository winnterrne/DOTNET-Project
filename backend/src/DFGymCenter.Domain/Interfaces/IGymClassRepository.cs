using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IGymClassRepository : IGenericRepository<GymClass>
{
    Task<GymClass?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GymClass>> GetAllWithDetailsAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
}
