using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface ITrainerRepository : IGenericRepository<Trainer>
{
    Task<Trainer?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Trainer?> GetByUserIdWithDetailsAsync(
        Guid userId,
        bool includeAvailabilities = false,
        bool asNoTracking = false,
        CancellationToken cancellationToken = default);
    Task<Trainer?> GetWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IEnumerable<Trainer>> GetAllWithDetailsAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
}
