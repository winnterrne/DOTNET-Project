using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Application.Services.Implementations;

public class MembershipPlanService : IMembershipPlanService
{
    private readonly IMembershipPlanRepository _planRepo;
    private readonly IAppDbContext _context;

    public MembershipPlanService(IMembershipPlanRepository planRepo, IAppDbContext context)
    {
        _planRepo = planRepo;
        _context = context;
    }

    public async Task<List<MembershipPlanDto>> GetAllAsync(CancellationToken ct = default)
    {
        var plans = await _planRepo.GetAllWithBranchesAsync(ct);
        return plans.Select(MapToDto).ToList();
    }

    public async Task<MembershipPlanDto> CreateAsync(CreatePlanDto dto, CancellationToken ct = default)
    {
        var planType = NormalizeAndValidatePlanType(dto.PlanType);

        var plan = new MembershipPlan
        {
            Name = dto.Name,
            DurationDays = dto.DurationDays,
            Price = dto.Price,
            PriorityLevel = dto.PriorityLevel,
            MaxBookingsPerMonth = dto.MaxBookingsPerMonth,
            MaxFreezeTimes = dto.MaxFreezeTimes,
            MaxFreezeDays = dto.MaxFreezeDays,
            IsAllBranches = dto.IsAllBranches,
            PlanType = planType,
            PtSessions = dto.PtSessions
        };

        if (!dto.IsAllBranches)
        {
            await ValidateAndAssignBranchesAsync(plan, dto.BranchIds, ct);
        }

        await _planRepo.AddAsync(plan, ct);
        await _context.SaveChangesAsync(ct);

        var created = await _planRepo.GetByIdWithBranchesAsync(plan.Id, ct);
        return MapToDto(created!);
    }

    public async Task<MembershipPlanDto> UpdateAsync(Guid id, UpdatePlanDto dto, CancellationToken ct = default)
    {
        var plan = await _planRepo.GetByIdWithBranchesAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy gói tập với mã: {id}");

        plan.Name = dto.Name;
        plan.DurationDays = dto.DurationDays;
        plan.Price = dto.Price;
        plan.PriorityLevel = dto.PriorityLevel;
        plan.MaxBookingsPerMonth = dto.MaxBookingsPerMonth;
        plan.MaxFreezeTimes = dto.MaxFreezeTimes;
        plan.MaxFreezeDays = dto.MaxFreezeDays;
        plan.IsAllBranches = dto.IsAllBranches;
        plan.PlanType = NormalizeAndValidatePlanType(dto.PlanType);
        plan.PtSessions = dto.PtSessions;

        plan.PlanBranches.Clear();
        if (!dto.IsAllBranches)
        {
            await ValidateAndAssignBranchesAsync(plan, dto.BranchIds, ct);
        }

        await _context.SaveChangesAsync(ct);

        var updated = await _planRepo.GetByIdWithBranchesAsync(plan.Id, ct);
        return MapToDto(updated!);
    }

    private static string NormalizeAndValidatePlanType(string planType)
    {
        var normalized = (planType ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized != "MEMBERSHIP" && normalized != "PT_PACKAGE")
            throw new ValidationException("PlanType chỉ chấp nhận 'MEMBERSHIP' hoặc 'PT_PACKAGE'.");
        return normalized;
    }

    private async Task ValidateAndAssignBranchesAsync(MembershipPlan plan, List<Guid> branchIds, CancellationToken ct)
    {
        var distinctIds = branchIds.Distinct().ToList();
        if (distinctIds.Count == 0)
            throw new ValidationException("Gói không áp dụng toàn hệ thống phải chọn ít nhất 1 chi nhánh.");

        var validCount = await _context.Branches.CountAsync(b => distinctIds.Contains(b.Id) && b.IsActive, ct);
        if (validCount != distinctIds.Count)
            throw new ValidationException("Danh sách chi nhánh chứa chi nhánh không tồn tại hoặc đã ngưng hoạt động.");

        foreach (var branchId in distinctIds)
        {
            plan.PlanBranches.Add(new PlanBranch
            {
                PlanId = plan.Id,
                BranchId = branchId
            });
        }
    }

    private static MembershipPlanDto MapToDto(MembershipPlan p) => new(
        p.Id,
        p.Name,
        p.DurationDays,
        p.Price,
        p.PriorityLevel,
        p.MaxBookingsPerMonth,
        p.MaxFreezeTimes,
        p.MaxFreezeDays,
        p.IsAllBranches,
        p.PlanType,
        p.PtSessions,
        p.PlanBranches.Select(pb => new PlanBranchItemDto(pb.BranchId, pb.Branch?.Name ?? string.Empty)).ToList()
    );
}
