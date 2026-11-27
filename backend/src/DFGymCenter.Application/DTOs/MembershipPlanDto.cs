namespace DFGymCenter.Application.DTOs;

public record PlanBranchItemDto(Guid BranchId, string BranchName);

public record MembershipPlanDto(
    Guid Id,
    string Name,
    int DurationDays,
    decimal Price,
    int PriorityLevel,
    int MaxBookingsPerMonth,
    int MaxFreezeTimes,
    int MaxFreezeDays,
    bool IsAllBranches,
    string PlanType,
    int PtSessions,
    List<PlanBranchItemDto> AllowedBranches
);

public record CreatePlanDto(
    string Name,
    int DurationDays,
    decimal Price,
    int PriorityLevel,
    int MaxBookingsPerMonth,
    int MaxFreezeTimes,
    int MaxFreezeDays,
    bool IsAllBranches,
    string PlanType,
    int PtSessions,
    List<Guid> BranchIds
);

public record UpdatePlanDto(
    string Name,
    int DurationDays,
    decimal Price,
    int PriorityLevel,
    int MaxBookingsPerMonth,
    int MaxFreezeTimes,
    int MaxFreezeDays,
    bool IsAllBranches,
    string PlanType,
    int PtSessions,
    List<Guid> BranchIds
);
