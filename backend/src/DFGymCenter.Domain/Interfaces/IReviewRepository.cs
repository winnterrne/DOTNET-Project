using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IReviewRepository : IGenericRepository<Review>
{
    Task<IReadOnlyList<Review>> GetByTrainerIdWithDetailsAsync(
        Guid trainerId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Review>> GetByClassIdWithDetailsAsync(
        Guid classId,
        CancellationToken cancellationToken = default);
}
