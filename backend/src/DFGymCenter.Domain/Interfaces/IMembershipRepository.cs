using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IMembershipRepository : IGenericRepository<Membership>
{
    Task<IReadOnlyList<Membership>> GetByMemberIdWithPlanAndFreezeAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Membership>> GetByMemberIdFullDetailsAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);
    Task<Membership?> GetByIdAndMemberIdWithDetailsAsync(
        Guid membershipId,
        Guid memberId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Membership>> GetActiveByMemberIdWithPlanAsync(
        Guid memberId,
        DateTime nowUtc,
        CancellationToken cancellationToken = default);
    Task<Membership?> GetLatestValidGymMembershipAsync(
        Guid memberId,
        DateTime todayVn,
        Guid? excludeMembershipId = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Membership>> GetAllWithPlanAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Membership>> GetByMemberIdForUpdateAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);
}
