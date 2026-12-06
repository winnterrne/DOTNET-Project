using DFGymCenter.Application.DTOs;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;

namespace DFGymCenter.Application.Services.Implementations;

internal static class MembershipMappingHelpers
{
    public static MembershipPlanDto MapPlanDto(MembershipPlan p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        DurationDays = p.DurationDays,
        Price = p.Price,
        PriorityLevel = p.PriorityLevel,
        MaxBookingsPerMonth = p.MaxBookingsPerMonth,
        MaxFreezeTimes = p.MaxFreezeTimes,
        MaxFreezeDays = p.MaxFreezeDays,
        IsAllBranches = p.IsAllBranches,
        PlanType = SchedulingHelpers.IsPtPlan(p.PlanType) ? "PT" : "MEMBERSHIP",
        PtSessions = p.PtSessions,
        BranchIds = p.PlanBranches.Select(pb => pb.BranchId).ToList(),
        BranchNames = p.PlanBranches.Where(pb => pb.Branch != null).Select(pb => pb.Branch!.Name).ToList(),
        AllowedBranches = p.PlanBranches.Select(pb => new PlanBranchItemDto(pb.BranchId, pb.Branch?.Name ?? string.Empty)).ToList(),
        IsActive = p.IsActive
    };

    public static MembershipDto MapMembershipDto(Membership m, string? memberName = null)
    {
        var approvedFreezes = m.FreezeRequests?
            .Where(f => f.Status == FreezeRequestStatus.Approved)
            .ToList() ?? new List<FreezeRequest>();

        var firstPayment = m.Payments?
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefault();

        var resolvedMemberName = !string.IsNullOrWhiteSpace(memberName)
            ? memberName
            : m.Member?.User?.FullName ?? "Hội viên";

        return new MembershipDto
        {
            Id = m.Id,
            MemberId = m.MemberId,
            MemberName = resolvedMemberName,
            PlanId = m.PlanId,
            PlanName = m.Plan?.Name ?? string.Empty,
            PlanType = SchedulingHelpers.IsPtPlan(m.Plan?.PlanType) ? "PT" : "MEMBERSHIP",
            Price = m.Plan?.Price ?? 0,
            PriorityLevel = m.Plan?.PriorityLevel ?? 1,
            DurationDays = m.Plan?.DurationDays ?? 30,
            MaxBookingsPerMonth = m.Plan?.MaxBookingsPerMonth ?? 0,
            BranchId = m.BranchId,
            BranchName = m.Branch?.Name,
            IsAllBranches = m.Plan?.IsAllBranches ?? true,
            BranchIds = m.Plan?.PlanBranches?.Select(pb => pb.BranchId).ToList() ?? new List<Guid>(),
            RenewedFromId = m.RenewedFromId,
            IsRenewal = m.RenewedFromId.HasValue,
            StartDate = SchedulingHelpers.Utc(m.StartDate),
            EndDate = SchedulingHelpers.Utc(m.EndDate),
            RemainingSessions = m.RemainingSessions,
            TotalPtSessions = m.Plan?.PtSessions ?? m.RemainingSessions,
            MaxFreezeTimes = m.Plan?.MaxFreezeTimes ?? 0,
            MaxFreezeDays = m.Plan?.MaxFreezeDays ?? 0,
            FreezeCountUsed = approvedFreezes.Count,
            FreezeDaysUsed = approvedFreezes.Sum(f => f.Days),
            Status = m.Status.ToString(),
            PayStatus = m.Status == MembershipStatus.Pending
                ? "pending_payment"
                : m.Status == MembershipStatus.Cancelled
                    ? "cancelled"
                    : "paid",
            CreatedAt = firstPayment != null ? SchedulingHelpers.Utc(firstPayment.CreatedAt) : SchedulingHelpers.Utc(m.StartDate)
        };
    }

    public static PaymentDto MapPaymentDto(Payment p, string? memberName = null)
    {
        var plan = p.Membership?.Plan;
        var isPt = SchedulingHelpers.IsPtPlan(plan?.PlanType);
        var isRenewal = p.Membership?.RenewedFromId.HasValue ?? false;
        var descPrefix = isPt ? "Mua gói PT" : isRenewal ? "Gia hạn gói" : "Mua gói";

        var resolvedMemberName = !string.IsNullOrWhiteSpace(memberName)
            ? memberName
            : p.Membership?.Member?.User?.FullName ?? "Hội viên";

        return new PaymentDto
        {
            Id = p.Id,
            MembershipId = p.MembershipId,
            MemberId = p.Membership?.MemberId ?? Guid.Empty,
            MemberName = resolvedMemberName,
            PlanId = p.Membership?.PlanId ?? Guid.Empty,
            PlanName = plan?.Name ?? string.Empty,
            PlanType = isPt ? "PT" : "MEMBERSHIP",
            BranchId = p.Membership?.BranchId,
            BranchName = p.Membership?.Branch?.Name,
            Description = plan != null ? $"{descPrefix}: {plan.Name}" : "Thanh toán gói tập",
            Amount = p.Amount,
            Method = p.Method,
            Status = p.Status.ToString(),
            GatewayTxnCode = p.GatewayTxnCode,
            CreatedAt = SchedulingHelpers.Utc(p.CreatedAt),
            PaidAt = SchedulingHelpers.Utc(p.PaidAt)
        };
    }
}
