using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IMembershipService
{
    Task<bool> IsActiveOnAsync(Guid memberId, DateTime date, CancellationToken ct = default);
    Task<bool> CanAccessBranchAsync(Guid memberId, Guid branchId, DateTime? date = null, CancellationToken ct = default);
    Task<MembershipDto> BuyMembershipAsync(Guid memberId, BuyMembershipDto dto, CancellationToken ct = default);
    Task<MembershipDto> RenewMembershipAsync(Guid memberId, RenewMembershipDto dto, CancellationToken ct = default);
    Task<List<MembershipDto>> GetMyMembershipsAsync(Guid memberId, CancellationToken ct = default);
}
