using DFGymCenter.Domain.Enums;

namespace DFGymCenter.Application.DTOs;

public record MembershipDto(
    Guid Id,
    Guid MemberId,
    Guid PlanId,
    string PlanName,
    string PlanType,
    Guid? BranchId,
    string? BranchName,
    Guid? RenewedFromId,
    DateTime StartDate,
    DateTime EndDate,
    int RemainingSessions,
    MembershipStatus Status
);

public record BuyMembershipDto(
    Guid PlanId,
    Guid BranchId
);

public record RenewMembershipDto(
    Guid RenewedFromId,
    Guid? PlanId,
    Guid BranchId
);
