using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IGymClassRepository : IGenericRepository<GymClass>
{
    Task<IReadOnlyList<GymClass>> GetAllWithDetailsAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GymClass>> GetAllWithDetailsAsync(
        Guid? branchId,
        Guid? trainerId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GymClass>> GetAllWithBranchAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default);
    Task<GymClass?> GetByIdWithDetailsAsync(
        Guid id,
        CancellationToken cancellationToken = default);
    Task<bool> HasRoomConflictAsync(
        Guid branchId,
        string room,
        int dayOfWeek,
        TimeSpan startTime,
        TimeSpan endTime,
        Guid? excludeClassId = null,
        CancellationToken cancellationToken = default);
    Task<bool> HasTrainerClassConflictAsync(
        Guid trainerId,
        int dayOfWeek,
        TimeSpan startTime,
        TimeSpan endTime,
        Guid? excludeClassId = null,
        CancellationToken cancellationToken = default);
}
