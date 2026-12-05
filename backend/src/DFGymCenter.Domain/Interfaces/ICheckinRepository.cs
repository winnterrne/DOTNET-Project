using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;

namespace DFGymCenter.Domain.Interfaces;

public interface ICheckinRepository : IGenericRepository<Checkin>
{
    Task<Checkin?> GetOpenCheckinByMemberIdAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);
    Task<Checkin?> GetByIdWithDetailsAsync(
        Guid id,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Checkin>> GetActiveCheckinsAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Checkin>> GetHistoryAsync(
        Guid? branchId = null,
        Guid? memberId = null,
        CheckinMethod? method = null,
        DateTime? fromDateUtc = null,
        DateTime? toDateUtc = null,
        string? search = null,
        int take = 200,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Checkin>> GetAllOpenCheckinsWithBranchAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<Guid, DateTime>> GetCheckedInMemberTimesOnDateAsync(
        Guid branchId,
        DateTime fromUtc,
        DateTime toUtc,
        IEnumerable<Guid> memberIds,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Checkin>> GetAllByBranchAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default);
    Task<Checkin?> GetOpenCheckinAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<Checkin?> GetRecentCheckinAsync(Guid memberId, DateTime since, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Checkin>> GetOpenCheckinByBranchAsync(Guid branchId, CancellationToken cancellationToken = default);
    Task<int> CountOpenCheckinByBranchAsync(Guid branchId, CancellationToken cancellationToken = default);
}
