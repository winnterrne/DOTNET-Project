using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Application.Services.Implementations;

public class MembershipService : IMembershipService
{
    private readonly IMembershipRepository _membershipRepo;
    private readonly IMembershipPlanRepository _planRepo;
    private readonly IAppDbContext _context;

    public MembershipService(
        IMembershipRepository membershipRepo,
        IMembershipPlanRepository planRepo,
        IAppDbContext context)
    {
        _membershipRepo = membershipRepo;
        _planRepo = planRepo;
        _context = context;
    }

    public async Task<bool> IsActiveOnAsync(Guid memberId, DateTime date, CancellationToken ct = default)
    {
        return await _membershipRepo.HasActiveMembershipAsync(memberId, "MEMBERSHIP", date, ct);
    }

    public async Task<bool> CanAccessBranchAsync(Guid memberId, Guid branchId, DateTime? date = null, CancellationToken ct = default)
    {
        var checkDate = date ?? DateTime.UtcNow;
        var activeMemberships = await _membershipRepo.GetActiveMembershipsOnDateAsync(memberId, checkDate, ct);

        return activeMemberships.Any(m =>
            m.Plan.IsAllBranches ||
            m.BranchId == branchId ||
            m.Plan.PlanBranches.Any(pb => pb.BranchId == branchId));
    }

    public async Task<MembershipDto> BuyMembershipAsync(Guid memberId, BuyMembershipDto dto, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var plan = await _planRepo.GetByIdWithBranchesAsync(dto.PlanId, ct)
            ?? throw new NotFoundException($"Không tìm thấy gói tập với mã: {dto.PlanId}");

        await ValidateBranchForPlanAsync(plan, dto.BranchId, ct);

        if (plan.PlanType == "MEMBERSHIP")
        {
            if (await _membershipRepo.HasAnyValidMembershipAsync(memberId, "MEMBERSHIP", now, ct))
                throw new DomainException("Bạn đang có gói MEMBERSHIP hiệu lực. Vui lòng sử dụng chức năng gia hạn.");

            await CancelExistingPendingAsync(memberId, "MEMBERSHIP", ct);
        }
        else if (plan.PlanType == "PT_PACKAGE")
        {
            if (!await _membershipRepo.HasAnyValidMembershipAsync(memberId, "MEMBERSHIP", now, ct))
                throw new DomainException("Bạn cần có gói MEMBERSHIP đang hiệu lực trước khi mua gói PT.");

            await CancelExistingPendingAsync(memberId, "PT_PACKAGE", ct);
        }

        var membership = new Membership
        {
            MemberId = memberId,
            PlanId = plan.Id,
            BranchId = dto.BranchId,
            StartDate = now,
            EndDate = now.AddDays(plan.DurationDays),
            RemainingSessions = plan.PtSessions,
            Status = MembershipStatus.Pending
        };

        await _membershipRepo.AddAsync(membership, ct);
        await _context.SaveChangesAsync(ct);

        var created = await _membershipRepo.GetByIdWithDetailsAsync(membership.Id, ct);
        return MapToDto(created!);
    }

    public async Task<MembershipDto> RenewMembershipAsync(Guid memberId, RenewMembershipDto dto, CancellationToken ct = default)
    {
        var oldMembership = await _membershipRepo.GetByIdWithDetailsAsync(dto.RenewedFromId, ct)
            ?? throw new NotFoundException($"Không tìm thấy gói tập cần gia hạn: {dto.RenewedFromId}");

        if (oldMembership.MemberId != memberId)
            throw new DomainException("Bạn không có quyền gia hạn gói tập này.");

        if (oldMembership.Status == MembershipStatus.Pending || oldMembership.Status == MembershipStatus.Cancelled)
            throw new DomainException("Chỉ có thể gia hạn từ gói đã kích hoạt hoặc đã hết hạn.");

        var targetPlanId = dto.PlanId ?? oldMembership.PlanId;
        var plan = await _planRepo.GetByIdWithBranchesAsync(targetPlanId, ct)
            ?? throw new NotFoundException($"Không tìm thấy gói tập gia hạn: {targetPlanId}");

        await ValidateBranchForPlanAsync(plan, dto.BranchId, ct);
        await CancelExistingPendingAsync(memberId, plan.PlanType, ct);

        var now = DateTime.UtcNow;
        var newStartDate = oldMembership.EndDate > now ? oldMembership.EndDate : now;

        var renewed = new Membership
        {
            MemberId = memberId,
            PlanId = plan.Id,
            BranchId = dto.BranchId,
            RenewedFromId = oldMembership.Id,
            StartDate = newStartDate,
            EndDate = newStartDate.AddDays(plan.DurationDays),
            RemainingSessions = plan.PtSessions,
            Status = MembershipStatus.Pending
        };

        await _membershipRepo.AddAsync(renewed, ct);
        await _context.SaveChangesAsync(ct);

        var created = await _membershipRepo.GetByIdWithDetailsAsync(renewed.Id, ct);
        return MapToDto(created!);
    }

    public async Task<List<MembershipDto>> GetMyMembershipsAsync(Guid memberId, CancellationToken ct = default)
    {
        var list = await _membershipRepo.GetByMemberIdAsync(memberId, ct);
        return list.Select(MapToDto).ToList();
    }

    private async Task ValidateBranchForPlanAsync(MembershipPlan plan, Guid branchId, CancellationToken ct)
    {
        var branchExists = await _context.Branches.AnyAsync(b => b.Id == branchId && b.IsActive, ct);
        if (!branchExists)
            throw new ValidationException("Chi nhánh không tồn tại hoặc đã ngưng hoạt động.");

        if (!plan.IsAllBranches && !plan.PlanBranches.Any(pb => pb.BranchId == branchId))
            throw new ValidationException("Chi nhánh bạn chọn không nằm trong phạm vi áp dụng của gói tập này.");
    }

    private async Task CancelExistingPendingAsync(Guid memberId, string planType, CancellationToken ct)
    {
        var pendings = await _membershipRepo.GetPendingByMemberAndTypeAsync(memberId, planType, ct);
        foreach (var item in pendings)
        {
            item.Status = MembershipStatus.Cancelled;
        }
    }

    private static MembershipDto MapToDto(Membership m) => new(
        m.Id,
        m.MemberId,
        m.PlanId,
        m.Plan.Name,
        m.Plan.PlanType,
        m.BranchId,
        m.Branch?.Name,
        m.RenewedFromId,
        m.StartDate,
        m.EndDate,
        m.RemainingSessions,
        m.Status
    );
}
