using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

using INotificationService = DFGymCenter.Application.Services.Interfaces.INotificationService;

namespace DFGymCenter.Application.Services.Implementations;

public class GymRuleService : IGymRuleService
{
    private readonly IGymRuleRepository _ruleRepo;
    private readonly INotificationService _notificationService;
    private readonly IAppDbContext _context;

    public GymRuleService(
        IGymRuleRepository ruleRepo,
        INotificationService notificationService,
        IAppDbContext context)
    {
        _ruleRepo = ruleRepo;
        _notificationService = notificationService;
        _context = context;
    }

    public async Task<List<GymRuleDto>> GetRulesAsync(Guid? branchId = null, bool includeInactive = false, CancellationToken ct = default)
    {
        var rules = await _ruleRepo.GetRulesAsync(branchId, includeInactive, ct);
        return rules.Select(MapToDto).ToList();
    }

    public async Task<GymRuleDto> CreateAsync(Guid? createdByUserId, CreateGymRuleDto dto, CancellationToken ct = default)
    {
        await ValidateBranchIfSpecifiedAsync(dto.BranchId, ct);

        var rule = new GymRule
        {
            BranchId = dto.BranchId,
            CreatedBy = createdByUserId,
            Title = dto.Title.Trim(),
            Content = dto.Content.Trim(),
            Category = string.IsNullOrWhiteSpace(dto.Category) ? "GENERAL" : dto.Category.Trim().ToUpperInvariant(),
            IsActive = dto.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        await _ruleRepo.AddAsync(rule, ct);
        await _context.SaveChangesAsync(ct);

        var created = await _ruleRepo.GetByIdWithBranchAsync(rule.Id, ct);

        if (created!.IsActive)
        {
            await NotifyMembersForRuleAsync(created, isNew: true, ct);
        }

        return MapToDto(created);
    }

    public async Task<GymRuleDto> UpdateAsync(Guid id, UpdateGymRuleDto dto, CancellationToken ct = default)
    {
        var rule = await _ruleRepo.GetByIdWithBranchAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy nội quy với mã: {id}");

        await ValidateBranchIfSpecifiedAsync(dto.BranchId, ct);

        rule.BranchId = dto.BranchId;
        rule.Title = dto.Title.Trim();
        rule.Content = dto.Content.Trim();
        rule.Category = string.IsNullOrWhiteSpace(dto.Category) ? "GENERAL" : dto.Category.Trim().ToUpperInvariant();
        rule.IsActive = dto.IsActive;
        rule.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(ct);

        var updated = await _ruleRepo.GetByIdWithBranchAsync(rule.Id, ct);

        if (updated!.IsActive)
        {
            await NotifyMembersForRuleAsync(updated, isNew: false, ct);
        }

        return MapToDto(updated);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var rule = await _ruleRepo.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy nội quy với mã: {id}");

        _ruleRepo.Delete(rule);
        await _context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Gửi thông báo GYM_RULE_UPDATED hàng loạt theo phạm vi gói/chi nhánh của hội viên đang có gói hiệu lực.
    /// </summary>
    private async Task NotifyMembersForRuleAsync(GymRule rule, bool isNew, CancellationToken ct)
    {
        var todayVn = SchedulingHelpers.ToVietnamDate(DateTime.UtcNow);

        var activeMembershipsQuery = _context.Memberships
            .AsNoTracking()
            .Where(m => (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
                        m.EndDate >= todayVn);

        if (rule.BranchId.HasValue)
        {
            var targetBranchId = rule.BranchId.Value;
            activeMembershipsQuery = activeMembershipsQuery.Where(m =>
                m.Plan.IsAllBranches ||
                m.BranchId == targetBranchId ||
                m.Plan.PlanBranches.Any(pb => pb.BranchId == targetBranchId));
        }

        var targetUserIds = await activeMembershipsQuery
            .Select(m => m.Member.UserId)
            .Distinct()
            .ToListAsync(ct);

        if (targetUserIds.Count == 0) return;

        var scopeLabel = rule.Branch != null ? $"chi nhánh {rule.Branch.Name}" : "toàn hệ thống";
        var actionLabel = isNew ? "Nội quy mới" : "Cập nhật nội quy";
        var title = $"{actionLabel} ({scopeLabel}): {rule.Title}";
        var content = rule.Content.Length > 180 ? $"{rule.Content[..180]}..." : rule.Content;

        await _notificationService.SendBatchAsync(
            targetUserIds,
            "GYM_RULE_UPDATED",
            title,
            content,
            "GymRule",
            rule.Id,
            ct);
    }

    private async Task ValidateBranchIfSpecifiedAsync(Guid? branchId, CancellationToken ct)
    {
        if (!branchId.HasValue) return;

        var exists = await _context.Branches.AnyAsync(b => b.Id == branchId.Value && b.IsActive, ct);
        if (!exists)
            throw new ValidationException("Chi nhánh không tồn tại hoặc đã ngưng hoạt động.");
    }

    private static GymRuleDto MapToDto(GymRule r) => new(
        r.Id,
        r.BranchId,
        r.Branch?.Name,
        r.Title,
        r.Content,
        r.Category,
        r.IsActive,
        SchedulingHelpers.Utc(r.CreatedAt),
        SchedulingHelpers.Utc(r.UpdatedAt)
    );
}
