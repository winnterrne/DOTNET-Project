using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IWaitlistRepository : IGenericRepository<WaitlistEntry>
{
    Task<WaitlistEntry?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WaitlistEntry>> GetWaitingEntriesBySessionAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WaitlistEntry>> GetByMemberIdWithDetailsAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<bool> IsMemberInWaitlistAsync(Guid memberId, Guid sessionId, CancellationToken cancellationToken = default);
    Task<int> GetWaitlistPositionAsync(Guid sessionId, int priorityLevel, DateTime registeredAt, CancellationToken cancellationToken = default);
}
