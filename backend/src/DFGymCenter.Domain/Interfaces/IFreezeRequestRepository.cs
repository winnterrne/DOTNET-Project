using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;

namespace DFGymCenter.Domain.Interfaces;

public interface IFreezeRequestRepository : IGenericRepository<FreezeRequest>
{
    Task<IReadOnlyList<FreezeRequest>> GetByMemberIdWithDetailsAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FreezeRequest>> GetAllWithDetailsAsync(
        FreezeRequestStatus? status = null,
        Guid? branchId = null,
        CancellationToken cancellationToken = default);
    Task<FreezeRequest?> GetByIdWithFullDetailsAsync(
        Guid id,
        CancellationToken cancellationToken = default);
    Task<int> CountPendingAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
}
