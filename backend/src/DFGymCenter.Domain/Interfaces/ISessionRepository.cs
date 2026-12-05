using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface ISessionRepository : IGenericRepository<ClassSession>
{
    Task<ClassSession?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ClassSession>> GetByClassIdAsync(Guid classId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ClassSession>> GetAllSessionsAsync(Guid? classId = null, Guid? branchId = null, Guid? trainerId = null, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<bool> HasRoomConflictAsync(Guid branchId, string room, DateTime startAt, DateTime endAt, Guid? excludeSessionId = null, CancellationToken cancellationToken = default);
    Task<bool> HasTrainerConflictAsync(Guid trainerId, DateTime startAt, DateTime endAt, Guid? excludeSessionId = null, CancellationToken cancellationToken = default);
    Task<DateTime?> GetLastSessionDateAsync(Guid classId, CancellationToken cancellationToken = default);
    Task AddRangeAsync(IEnumerable<ClassSession> sessions, CancellationToken cancellationToken = default);
}
