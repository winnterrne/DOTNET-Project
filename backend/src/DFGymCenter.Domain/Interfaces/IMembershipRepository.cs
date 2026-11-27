using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IMembershipRepository : IGenericRepository<Membership>
{
    Task<List<Membership>> GetByMemberIdAsync(Guid memberId, CancellationToken ct = default);
    Task<Membership?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default);
    Task<bool> HasActiveMembershipAsync(Guid memberId, string planType, DateTime onDate, CancellationToken ct = default);
    Task<bool> HasAnyValidMembershipAsync(Guid memberId, string planType, DateTime onDate, CancellationToken ct = default);
    Task<List<Membership>> GetPendingByMemberAndTypeAsync(Guid memberId, string planType, CancellationToken ct = default);
    Task<List<Membership>> GetActiveMembershipsOnDateAsync(Guid memberId, DateTime onDate, CancellationToken ct = default);
}
