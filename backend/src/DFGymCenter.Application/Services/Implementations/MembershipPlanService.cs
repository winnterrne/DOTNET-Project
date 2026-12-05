using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;

namespace DFGymCenter.Application.Services.Implementations;

public class MembershipPlanService : IMembershipPlanService
{
    private readonly IMembershipPlanRepository _planRepo;
    private readonly IBranchRepository _branchRepo;
    private readonly IUnitOfWork _unitOfWork;

    public MembershipPlanService(
        IMembershipPlanRepository planRepo,
        IBranchRepository branchRepo,
        IUnitOfWork unitOfWork)
    {
        _planRepo = planRepo;
        _branchRepo = branchRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<List<MembershipPlanDto>> GetAllAsync(CancellationToken ct = default)
    {
        var plans = await _planRepo.GetAllWithBranchesAsync(ct);
        return plans.Select(MembershipMappingHelpers.MapPlanDto).ToList();
    }

    public async Task<IReadOnlyList<MembershipPlanDto>> GetAllPlansAsync(
        string? planType = null,
        CancellationToken cancellationToken = default)
    {
        var plans = await _planRepo.GetAllWithBranchesAsync(planType, cancellationToken);
        return plans.Select(MembershipMappingHelpers.MapPlanDto).ToList();
    }

    public async Task<MembershipPlanDto?> GetPlanByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var plan = await _planRepo.GetByIdWithBranchesAsync(id, asNoTracking: true, cancellationToken);
        return plan == null ? null : MembershipMappingHelpers.MapPlanDto(plan);
    }

    public Task<MembershipPlanDto> CreateAsync(CreatePlanDto dto, CancellationToken ct = default) =>
        CreatePlanAsync(new CreateUpdateMembershipPlanRequest
        {
            Name = dto.Name,
            DurationDays = dto.DurationDays,
            Price = dto.Price,
            PriorityLevel = dto.PriorityLevel,
            MaxBookingsPerMonth = dto.MaxBookingsPerMonth,
            MaxFreezeTimes = dto.MaxFreezeTimes,
            MaxFreezeDays = dto.MaxFreezeDays,
            IsAllBranches = dto.IsAllBranches,
            PlanType = dto.PlanType,
            PtSessions = dto.PtSessions,
            BranchIds = dto.BranchIds
        }, ct);

    public Task<MembershipPlanDto> UpdateAsync(Guid id, UpdatePlanDto dto, CancellationToken ct = default) =>
        UpdatePlanAsync(id, new CreateUpdateMembershipPlanRequest
        {
            Name = dto.Name,
            DurationDays = dto.DurationDays,
            Price = dto.Price,
            PriorityLevel = dto.PriorityLevel,
            MaxBookingsPerMonth = dto.MaxBookingsPerMonth,
            MaxFreezeTimes = dto.MaxFreezeTimes,
            MaxFreezeDays = dto.MaxFreezeDays,
            IsAllBranches = dto.IsAllBranches,
            PlanType = dto.PlanType,
            PtSessions = dto.PtSessions,
            BranchIds = dto.BranchIds
        }, ct);

    public async Task<MembershipPlanDto> CreatePlanAsync(
        CreateUpdateMembershipPlanRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidatePlanRequest(request);
        var normalizedType = NormalizeAndValidatePlanType(request.PlanType);
        var isPt = SchedulingHelpers.IsPtPlan(normalizedType);

        var plan = new MembershipPlan
        {
            Name = request.Name.Trim(),
            DurationDays = request.DurationDays,
            Price = request.Price,
            PriorityLevel = isPt ? 1 : Math.Max(1, request.PriorityLevel),
            MaxBookingsPerMonth = isPt ? 0 : Math.Max(0, request.MaxBookingsPerMonth),
            MaxFreezeTimes = isPt ? 0 : Math.Max(0, request.MaxFreezeTimes),
            MaxFreezeDays = isPt ? 0 : Math.Max(0, request.MaxFreezeDays),
            IsAllBranches = request.IsAllBranches,
            PlanType = normalizedType,
            PtSessions = Math.Max(0, request.PtSessions),
            IsActive = request.IsActive
        };

        if (!request.IsAllBranches)
        {
            var validBranchIds = await ResolveValidBranchIdsAsync(request.BranchIds, cancellationToken);
            foreach (var bid in validBranchIds)
            {
                plan.PlanBranches.Add(new PlanBranch
                {
                    PlanId = plan.Id,
                    BranchId = bid
                });
            }
        }

        await _planRepo.AddAsync(plan, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var saved = await _planRepo.GetByIdWithBranchesAsync(plan.Id, asNoTracking: true, cancellationToken)
            ?? plan;

        return MembershipMappingHelpers.MapPlanDto(saved);
    }

    public async Task<MembershipPlanDto> UpdatePlanAsync(
        Guid id,
        CreateUpdateMembershipPlanRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidatePlanRequest(request);

        var plan = await _planRepo.GetByIdWithBranchesAsync(id, asNoTracking: false, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy gói tập với mã: {id}");

        var normalizedType = NormalizeAndValidatePlanType(request.PlanType);
        var isPt = SchedulingHelpers.IsPtPlan(normalizedType);

        plan.Name = request.Name.Trim();
        plan.DurationDays = request.DurationDays;
        plan.Price = request.Price;
        plan.PriorityLevel = isPt ? 1 : Math.Max(1, request.PriorityLevel);
        plan.MaxBookingsPerMonth = isPt ? 0 : Math.Max(0, request.MaxBookingsPerMonth);
        plan.MaxFreezeTimes = isPt ? 0 : Math.Max(0, request.MaxFreezeTimes);
        plan.MaxFreezeDays = isPt ? 0 : Math.Max(0, request.MaxFreezeDays);
        plan.IsAllBranches = request.IsAllBranches;
        plan.PlanType = normalizedType;
        plan.PtSessions = Math.Max(0, request.PtSessions);
        plan.IsActive = request.IsActive;

        if (plan.PlanBranches.Count > 0)
        {
            _planRepo.RemovePlanBranches(plan.PlanBranches);
        }

        if (!request.IsAllBranches)
        {
            var validBranchIds = await ResolveValidBranchIdsAsync(request.BranchIds, cancellationToken);
            foreach (var bid in validBranchIds)
            {
                await _planRepo.AddPlanBranchAsync(new PlanBranch
                {
                    PlanId = plan.Id,
                    BranchId = bid
                }, cancellationToken);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var saved = await _planRepo.GetByIdWithBranchesAsync(plan.Id, asNoTracking: true, cancellationToken)
            ?? plan;

        return MembershipMappingHelpers.MapPlanDto(saved);
    }

    public async Task DeletePlanAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var plan = await _planRepo.GetByIdWithMembershipsAndBranchesAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy gói tập với mã: {id}");

        if (plan.Memberships.Count > 0)
            throw new ValidationException($"Không thể xóa gói '{plan.Name}' vì đã có hội viên đăng ký sử dụng.");

        if (plan.PlanBranches.Count > 0)
            _planRepo.RemovePlanBranches(plan.PlanBranches);

        _planRepo.Delete(plan);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static void ValidatePlanRequest(CreateUpdateMembershipPlanRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ValidationException("Tên gói tập không được để trống.");
        if (request.DurationDays <= 0)
            throw new ValidationException("Thời hạn gói phải lớn hơn 0 ngày.");
        if (request.Price < 0)
            throw new ValidationException("Giá gói tập không được âm.");
    }

    private static string NormalizeAndValidatePlanType(string? planType)
    {
        var normalized = (planType ?? "MEMBERSHIP").Trim().ToUpperInvariant();
        if (normalized == "PT" || normalized == "PT_PACKAGE")
            return "PT";
        if (normalized == "MEMBERSHIP")
            return "MEMBERSHIP";
        throw new ValidationException("PlanType chỉ chấp nhận 'MEMBERSHIP', 'PT' hoặc 'PT_PACKAGE'.");
    }

    private async Task<List<Guid>> ResolveValidBranchIdsAsync(
        List<Guid>? branchIds,
        CancellationToken cancellationToken)
    {
        if (branchIds == null || branchIds.Count == 0)
            throw new ValidationException("Vui lòng chọn ít nhất một chi nhánh áp dụng khi không bật toàn hệ thống.");

        var existingIds = await _branchRepo.GetExistingIdsAsync(branchIds, cancellationToken);
        if (existingIds.Count == 0)
            throw new ValidationException("Không tìm thấy chi nhánh hợp lệ trong hệ thống.");

        return existingIds.ToList();
    }
}
