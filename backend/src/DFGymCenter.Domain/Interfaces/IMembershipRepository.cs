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

    Task<List<Membership>> GetByMemberIdAsync(Guid memberId, CancellationToken ct = default);
    Task<Membership?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default);
    Task<bool> HasActiveMembershipAsync(Guid memberId, string planType, DateTime onDate, CancellationToken ct = default);
    Task<bool> HasAnyValidMembershipAsync(Guid memberId, string planType, DateTime onDate, CancellationToken ct = default);
    Task<List<Membership>> GetPendingByMemberAndTypeAsync(Guid memberId, string planType, CancellationToken ct = default);
    Task<List<Membership>> GetActiveMembershipsOnDateAsync(Guid memberId, DateTime onDate, CancellationToken ct = default);
}
