using System.Data;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs.Equipment;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;

namespace DFGymCenter.Application.Services.Implementations;

public class EquipmentService : IEquipmentService
{
    private readonly IEquipmentRepository _equipmentRepository;
    private readonly IEquipmentIssueRepository _equipmentIssueRepository;
    private readonly IBranchRepository _branchRepository;
    private readonly IMemberRepository _memberRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly IUserRepository _userRepository;
    private readonly INotificationRepository _notificationRepository;
    private readonly IRealtimeNotifier _realtimeNotifier;
    private readonly IUnitOfWork _unitOfWork;

    public EquipmentService(
        IEquipmentRepository equipmentRepository,
        IEquipmentIssueRepository equipmentIssueRepository,
        IBranchRepository branchRepository,
        IMemberRepository memberRepository,
        IStaffRepository staffRepository,
        IUserRepository userRepository,
        INotificationRepository notificationRepository,
        IRealtimeNotifier realtimeNotifier,
        IUnitOfWork unitOfWork)
    {
        _equipmentRepository = equipmentRepository;
        _equipmentIssueRepository = equipmentIssueRepository;
        _branchRepository = branchRepository;
        _memberRepository = memberRepository;
        _staffRepository = staffRepository;
        _userRepository = userRepository;
        _notificationRepository = notificationRepository;
        _realtimeNotifier = realtimeNotifier;
        _unitOfWork = unitOfWork;
    }

    public async Task<IEnumerable<EquipmentDto>> GetAllAsync(
        Guid? branchId,
        Guid? userId = null,
        string? userRole = null,
        CancellationToken ct = default)
    {
        var effectiveBranchId = await ResolveBranchForOperatorAsync(userId, userRole, branchId, ct);
        var list = await _equipmentRepository.GetAllByBranchAsync(effectiveBranchId, ct);
        return list.Select(MapEquipment);
    }

    public async Task<EquipmentDto?> GetByIdAsync(
        Guid id,
        Guid? userId = null,
        string? userRole = null,
        CancellationToken ct = default)
    {
        var eq = await _equipmentRepository.GetByIdAsync(id, ct);
        if (eq == null) return null;

        if (userId.HasValue)
            await EnsureStaffMatchesEquipmentBranchAsync(userId.Value, userRole, eq.BranchId, ct);

        return MapEquipment(eq);
    }

    public async Task<EquipmentDto> CreateAsync(CreateEquipmentDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new ValidationException("Tên thiết bị không được để trống.");

        if (string.IsNullOrWhiteSpace(dto.Category))
            throw new ValidationException("Loại thiết bị không được để trống.");

        var name = dto.Name.Trim();
        var category = dto.Category.Trim();
        if (name.Length > 150)
            throw new ValidationException("Tên thiết bị tối đa 150 ký tự.");
        if (category.Length > 100)
            throw new ValidationException("Loại thiết bị tối đa 100 ký tự.");

        var branchExists = await _branchRepository.ExistsAsync(dto.BranchId, ct);
        if (!branchExists)
            throw new NotFoundException("Chi nhánh không tồn tại.");

        var eq = new Equipment
        {
            BranchId = dto.BranchId,
            Name = name,
            Type = category,
            Status = EquipmentStatus.Operational,
            CreatedAt = DateTime.UtcNow
        };
        var code = !string.IsNullOrWhiteSpace(dto.Code)
            ? dto.Code.Trim().ToUpperInvariant()
            : $"EQ-{eq.Id.ToString()[..6].ToUpper()}";
        if (code.Length > 50)
            throw new ValidationException("Mã thiết bị tối đa 50 ký tự.");

        var existingEquipments = await _equipmentRepository.GetAllByBranchAsync(null, ct);
        if (existingEquipments.Any(x => !string.IsNullOrWhiteSpace(x.Code) && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)))
            throw new ValidationException($"Mã thiết bị '{code}' đã tồn tại trong hệ thống.");

        eq.Code = code;

        await _equipmentRepository.AddAsync(eq, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return MapEquipment(eq);
    }

    public async Task<EquipmentDto?> UpdateAsync(
        Guid id,
        UpdateEquipmentDto dto,
        Guid userId,
        string userRole,
        CancellationToken ct = default)
    {
        var eq = await _equipmentRepository.GetByIdAsync(id, ct);
        if (eq == null) return null;

        await EnsureStaffMatchesEquipmentBranchAsync(userId, userRole, eq.BranchId, ct);
        if (IsStaffRole(userRole) && dto.BranchId != eq.BranchId)
            throw new UnauthorizedAccessException("Lễ tân không được chuyển thiết bị sang chi nhánh khác.");

        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new ValidationException("Tên thiết bị không được để trống.");

        if (string.IsNullOrWhiteSpace(dto.Category))
            throw new ValidationException("Loại thiết bị không được để trống.");

        var name = dto.Name.Trim();
        var category = dto.Category.Trim();
        if (name.Length > 150)
            throw new ValidationException("Tên thiết bị tối đa 150 ký tự.");
        if (category.Length > 100)
            throw new ValidationException("Loại thiết bị tối đa 100 ký tự.");

        var branchExists = await _branchRepository.ExistsAsync(dto.BranchId, ct);
        if (!branchExists)
            throw new NotFoundException("Chi nhánh không tồn tại.");

        var resolvedCode = !string.IsNullOrWhiteSpace(dto.Code)
            ? dto.Code.Trim().ToUpperInvariant()
            : !string.IsNullOrWhiteSpace(eq.Code)
                ? eq.Code
                : $"EQ-{eq.Id.ToString()[..6].ToUpper()}";

        if (resolvedCode.Length > 50)
            throw new ValidationException("Mã thiết bị tối đa 50 ký tự.");

        var existingEquipments = await _equipmentRepository.GetAllByBranchAsync(null, ct);
        if (existingEquipments.Any(x => x.Id != eq.Id && !string.IsNullOrWhiteSpace(x.Code) && x.Code.Equals(resolvedCode, StringComparison.OrdinalIgnoreCase)))
            throw new ValidationException($"Mã thiết bị '{resolvedCode}' đã được gán cho thiết bị khác.");

        return await _unitOfWork.ExecuteInTransactionAsync(async innerCt =>
        {
            if (!string.IsNullOrWhiteSpace(dto.Status))
            {
                var nextStatus = ParseEquipmentStatus(dto.Status);
                if (eq.Status == EquipmentStatus.Decommissioned && nextStatus != EquipmentStatus.Decommissioned)
                    throw new ValidationException("Thiết bị đã thanh lý, không thể thay đổi trạng thái khác.");

                eq.Status = nextStatus;

                if (nextStatus == EquipmentStatus.Operational || nextStatus == EquipmentStatus.Decommissioned)
                {
                    await CloseActiveIssuesForEquipmentAsync(
                        eq.Id,
                        userId,
                        userRole,
                        nextStatus == EquipmentStatus.Operational ? IssueStatus.Fixed : IssueStatus.Closed,
                        nextStatus == EquipmentStatus.Operational
                            ? "Tự động đóng khi cập nhật thiết bị về trạng thái Hoạt động."
                            : "Tự động đóng khi thiết bị chuyển sang Đã thanh lý.",
                        innerCt);
                }
            }

            eq.BranchId = dto.BranchId;
            eq.Name = name;
            eq.Type = category;
            eq.Code = resolvedCode;

            _equipmentRepository.Update(eq);
            await _unitOfWork.SaveChangesAsync(innerCt);

            return MapEquipment(eq);
        }, IsolationLevel.Serializable, ct);
    }

    public async Task<bool> DeleteAsync(
        Guid id,
        Guid userId,
        string userRole,
        CancellationToken ct = default)
    {
        var eq = await _equipmentRepository.GetByIdAsync(id, ct);
        if (eq == null) return false;

        await EnsureStaffMatchesEquipmentBranchAsync(userId, userRole, eq.BranchId, ct);

        var reports = await _equipmentIssueRepository.GetReportsWithDetailsAsync(eq.Id, null, ct);
        if (reports.Any(r => r.Status == IssueStatus.Open || r.Status == IssueStatus.Investigating))
            throw new ValidationException("Không thể xóa thiết bị đang có phản ánh/sự cố chưa xử lý xong.");

        _equipmentRepository.Delete(eq);
        await _unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    public async Task<EquipmentDto?> UpdateStatusAsync(
        Guid id,
        string status,
        Guid userId,
        string userRole,
        CancellationToken ct = default)
    {
        var eq = await _equipmentRepository.GetByIdAsync(id, ct);
        if (eq == null) return null;

        await EnsureStaffMatchesEquipmentBranchAsync(userId, userRole, eq.BranchId, ct);

        if (eq.Status == EquipmentStatus.Decommissioned)
            throw new ValidationException("Thiết bị đã thanh lý, không thể thay đổi trạng thái khác.");

        return await _unitOfWork.ExecuteInTransactionAsync(async innerCt =>
        {
            var nextStatus = ParseEquipmentStatus(status);
            eq.Status = nextStatus;

            if (nextStatus == EquipmentStatus.Operational || nextStatus == EquipmentStatus.Decommissioned)
            {
                await CloseActiveIssuesForEquipmentAsync(
                    eq.Id,
                    userId,
                    userRole,
                    nextStatus == EquipmentStatus.Operational ? IssueStatus.Fixed : IssueStatus.Closed,
                    nextStatus == EquipmentStatus.Operational
                        ? "Tự động đóng khi chuyển thiết bị về trạng thái Hoạt động."
                        : "Tự động đóng khi thanh lý thiết bị.",
                    innerCt);
            }

            _equipmentRepository.Update(eq);
            await _unitOfWork.SaveChangesAsync(innerCt);

            return MapEquipment(eq);
        }, IsolationLevel.Serializable, ct);
    }

    public async Task<IEnumerable<EquipmentReportDto>> GetReportsAsync(
        Guid? equipmentId,
        Guid? branchId,
        Guid? userId = null,
        string? userRole = null,
        CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(userRole) && userRole.Equals("MEMBER", StringComparison.OrdinalIgnoreCase))
        {
            if (!userId.HasValue)
                return Array.Empty<EquipmentReportDto>();

            var member = await _memberRepository.GetByUserIdWithUserAsync(userId.Value, asNoTracking: true, ct);
            if (member == null)
                return Array.Empty<EquipmentReportDto>();

            var memberIssues = await _equipmentIssueRepository.GetReportsWithDetailsAsync(equipmentId, null, ct);
            return memberIssues.Where(i => i.ReportedBy == member.Id).Select(MapReport);
        }

        var effectiveBranchId = await ResolveBranchForOperatorAsync(userId, userRole, branchId, ct);
        var issues = await _equipmentIssueRepository.GetReportsWithDetailsAsync(equipmentId, effectiveBranchId, ct);
        return issues.Select(MapReport);
    }

    public async Task<EquipmentReportDto> CreateReportAsync(Guid userId, string userRole, CreateEquipmentReportDto dto, CancellationToken ct = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async innerCt =>
        {
            var eq = await _equipmentRepository.GetByIdAsync(dto.EquipmentId, innerCt)
                ?? throw new NotFoundException("Thiết bị không tồn tại.");

            if (eq.Status == EquipmentStatus.Decommissioned)
                throw new ValidationException("Thiết bị này đã thanh lý (Decommissioned), không thể báo hỏng.");

            var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, innerCt);
            var staff = member == null ? await _staffRepository.GetByUserIdWithUserAsync(userId, innerCt) : null;
            var isAdmin = userRole.Equals("ADMIN", StringComparison.OrdinalIgnoreCase);

            if (member == null && staff == null && !isAdmin)
                throw new ValidationException("Tài khoản không có quyền gửi phản ánh sự cố thiết bị.");

            if (staff != null && staff.BranchId != eq.BranchId)
                throw new UnauthorizedAccessException("Bạn chỉ có thể ghi nhận sự cố thiết bị tại chi nhánh của mình.");

            if (await _equipmentIssueRepository.HasActiveIssuesAsync(eq.Id, excludeIssueId: null, innerCt))
                throw new ValidationException($"Thiết bị '{eq.Name}' đang có phiếu phản ánh sự cố chưa xử lý xong.");

            var issue = new EquipmentIssue
            {
                EquipmentId = eq.Id,
                ReportedBy = member?.Id,
                HandledBy = member == null ? staff?.Id : null,
                Description = dto.Description.Trim(),
                Status = IssueStatus.Open,
                CreatedAt = DateTime.UtcNow
            };

            eq.Status = EquipmentStatus.Broken;
            _equipmentRepository.Update(eq);
            await _equipmentIssueRepository.AddAsync(issue, innerCt);

            if (member == null && staff == null && isAdmin)
            {
                var adminUser = await _userRepository.GetByIdAsync(userId, innerCt);
                var adminName = !string.IsNullOrWhiteSpace(adminUser?.FullName)
                    ? $"{adminUser.FullName} (Admin)"
                    : "Quản trị viên (Admin)";
                var initialLog = new EquipmentIssueLog
                {
                    IssueId = issue.Id,
                    StaffId = null,
                    ByName = adminName,
                    Note = issue.Description,
                    StatusAfter = IssueStatus.Open,
                    CreatedAt = issue.CreatedAt
                };
                await _equipmentIssueRepository.AddLogAsync(initialLog, innerCt);
                issue.Logs.Add(initialLog);
            }

            var branchStaffUserIds = (await _staffRepository.GetStaffUserIdsByBranchIdAsync(eq.BranchId, innerCt))
                .Where(id => id != userId)
                .Distinct()
                .ToList();

            const string notifTitle = "Phản ánh sự cố thiết bị mới";
            var notifContent = $"Thiết bị '{eq.Name}' vừa được báo hỏng: {issue.Description}";

            foreach (var staffUserId in branchStaffUserIds)
            {
                await _notificationRepository.AddAsync(new Notification
                {
                    UserId = staffUserId,
                    Type = "EquipmentIssue",
                    Title = notifTitle,
                    Content = notifContent,
                    RefType = "EquipmentIssue",
                    RefId = issue.Id,
                    IsRead = false,
                    CreatedAt = DateTime.UtcNow
                }, innerCt);
            }

            await _unitOfWork.SaveChangesAsync(innerCt);

            issue.Equipment = eq;
            issue.Reporter = member;
            issue.Handler = member == null ? staff : null;
            return MapReport(issue);
        }, IsolationLevel.Serializable, ct);
    }

    public async Task<EquipmentReportDto?> UpdateReportStatusAsync(
        Guid reportId,
        Guid userId,
        string userRole,
        UpdateReportStatusDto dto,
        CancellationToken ct = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async innerCt =>
        {
            var issue = await _equipmentIssueRepository.GetByIdWithDetailsAsync(reportId, innerCt);
            if (issue == null) return null;

            var staff = await _staffRepository.GetByUserIdWithUserAsync(userId, innerCt);

            if (IsStaffRole(userRole))
            {
                if (staff == null || staff.BranchId != issue.Equipment.BranchId)
                    throw new UnauthorizedAccessException("Bạn chỉ có thể xử lý sự cố thiết bị tại chi nhánh của mình.");
            }

            if (issue.Status == IssueStatus.Fixed || issue.Status == IssueStatus.Closed)
                throw new ValidationException("Phiếu báo hỏng này đã hoàn tất xử lý.");

            var nextStatus = ParseIssueStatus(dto.Status);
            issue.Status = nextStatus;

            var isAdmin = userRole.Equals("ADMIN", StringComparison.OrdinalIgnoreCase);
            var actorName = await ResolveActorNameAsync(userId, isAdmin, staff, innerCt);

            if (staff != null)
            {
                issue.HandledBy = staff.Id;
                issue.Handler = staff;
            }

            var log = new EquipmentIssueLog
            {
                IssueId = issue.Id,
                StaffId = staff?.Id,
                ByName = actorName,
                Note = dto.Note?.Trim() ?? string.Empty,
                StatusAfter = nextStatus,
                CreatedAt = DateTime.UtcNow,
                Staff = staff
            };
            await _equipmentIssueRepository.AddLogAsync(log, innerCt);
            if (!issue.Logs.Contains(log))
                issue.Logs.Add(log);

            if (issue.Equipment.Status != EquipmentStatus.Decommissioned)
            {
                if (nextStatus == IssueStatus.Investigating)
                {
                    issue.Equipment.Status = EquipmentStatus.UnderMaintenance;
                }
                else if (nextStatus == IssueStatus.Fixed || nextStatus == IssueStatus.Closed)
                {
                    var hasOtherActiveIssues = await _equipmentIssueRepository.HasActiveIssuesAsync(
                        issue.EquipmentId,
                        excludeIssueId: issue.Id,
                        innerCt);

                    if (!hasOtherActiveIssues)
                    {
                        issue.Equipment.Status = EquipmentStatus.Operational;
                    }
                    else if (issue.Equipment.Status == EquipmentStatus.Operational)
                    {
                        issue.Equipment.Status = EquipmentStatus.Broken;
                    }
                }
                else
                {
                    issue.Equipment.Status = EquipmentStatus.Broken;
                }
            }

            if ((nextStatus == IssueStatus.Fixed || nextStatus == IssueStatus.Closed) && issue.ReportedBy.HasValue)
            {
                var reporterUserId = issue.Reporter?.UserId
                    ?? (await _memberRepository.GetByIdOrUserIdWithDetailsAsync(issue.ReportedBy.Value, innerCt))?.UserId;

                if (reporterUserId.HasValue && reporterUserId.Value != Guid.Empty)
                {
                    var statusLabel = nextStatus == IssueStatus.Fixed ? "đã được khắc phục" : "đã được đóng";
                    var noteInfo = string.IsNullOrWhiteSpace(dto.Note) ? string.Empty : $" Ghi chú: {dto.Note.Trim()}";
                    const string notifyTitle = "Cập nhật xử lý sự cố thiết bị";
                    var notifyContent = $"Phản ánh sự cố thiết bị '{issue.Equipment.Name}' của bạn {statusLabel}.{noteInfo}";

                    await _notificationRepository.AddAsync(new Notification
                    {
                        UserId = reporterUserId.Value,
                        Type = nextStatus == IssueStatus.Fixed ? "SUCCESS" : "INFO",
                        Title = notifyTitle,
                        Content = notifyContent,
                        RefType = "EquipmentIssue",
                        RefId = issue.Id,
                        IsRead = false,
                        CreatedAt = DateTime.UtcNow
                    }, innerCt);
                }
            }

            await _unitOfWork.SaveChangesAsync(innerCt);

            return MapReport(issue);
        }, IsolationLevel.Serializable, ct);
    }

    private async Task<string> ResolveActorNameAsync(Guid userId, bool isAdmin, Staff? staff, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(staff?.User?.FullName))
            return staff.User.FullName;

        var actorUser = await _userRepository.GetByIdAsync(userId, ct);
        if (!string.IsNullOrWhiteSpace(actorUser?.FullName))
            return isAdmin ? $"{actorUser.FullName} (Admin)" : actorUser.FullName;

        return isAdmin ? "Quản trị viên (Admin)" : "Nhân viên";
    }

    private async Task CloseActiveIssuesForEquipmentAsync(
        Guid equipmentId,
        Guid userId,
        string userRole,
        IssueStatus resolvedStatus,
        string note,
        CancellationToken ct)
    {
        var activeIssues = await _equipmentIssueRepository.GetActiveByEquipmentIdAsync(equipmentId, ct);
        if (activeIssues.Count == 0) return;

        var isAdmin = userRole.Equals("ADMIN", StringComparison.OrdinalIgnoreCase);
        var staff = await _staffRepository.GetByUserIdWithUserAsync(userId, ct);
        var actorName = await ResolveActorNameAsync(userId, isAdmin, staff, ct);
        var now = DateTime.UtcNow;

        foreach (var activeIssue in activeIssues)
        {
            activeIssue.Status = resolvedStatus;
            if (staff != null)
            {
                activeIssue.HandledBy = staff.Id;
            }
            _equipmentIssueRepository.Update(activeIssue);

            await _equipmentIssueRepository.AddLogAsync(new EquipmentIssueLog
            {
                IssueId = activeIssue.Id,
                StaffId = staff?.Id,
                ByName = actorName,
                Note = note,
                StatusAfter = resolvedStatus,
                CreatedAt = now
            }, ct);
        }
    }

    private static bool IsStaffRole(string? userRole) =>
        !string.IsNullOrWhiteSpace(userRole) &&
        (userRole.Equals("Staff", StringComparison.OrdinalIgnoreCase) ||
         userRole.Equals("Receptionist", StringComparison.OrdinalIgnoreCase));

    private async Task<Guid?> ResolveBranchForOperatorAsync(
        Guid? userId,
        string? userRole,
        Guid? requestedBranchId,
        CancellationToken ct)
    {
        if (!IsStaffRole(userRole) || !userId.HasValue)
            return requestedBranchId;

        var staff = await _staffRepository.GetByUserIdWithUserAsync(userId.Value, ct);
        if (staff == null || staff.BranchId == Guid.Empty)
            throw new UnauthorizedAccessException("Tài khoản Lễ tân chưa được phân công chi nhánh.");

        if (requestedBranchId.HasValue && requestedBranchId.Value != Guid.Empty && requestedBranchId.Value != staff.BranchId)
            throw new UnauthorizedAccessException("Bạn chỉ có thể truy cập thiết bị và sự cố tại chi nhánh của mình.");

        return staff.BranchId;
    }

    private async Task EnsureStaffMatchesEquipmentBranchAsync(
        Guid userId,
        string? userRole,
        Guid equipmentBranchId,
        CancellationToken ct)
    {
        if (!IsStaffRole(userRole))
            return;

        var staff = await _staffRepository.GetByUserIdWithUserAsync(userId, ct);
        if (staff == null || staff.BranchId != equipmentBranchId)
            throw new UnauthorizedAccessException("Bạn chỉ có thể thao tác với thiết bị tại chi nhánh của mình.");
    }

    private static EquipmentDto MapEquipment(Equipment e) => new(
        e.Id,
        e.BranchId,
        e.Name,
        e.Type,
        !string.IsNullOrWhiteSpace(e.Code) ? e.Code : $"EQ-{e.Id.ToString()[..6].ToUpper()}",
        ToFrontendEquipmentStatus(e.Status),
        SchedulingHelpers.Utc(e.CreatedAt)
    );

    private static EquipmentReportDto MapReport(EquipmentIssue i)
    {
        var reporterUserId = i.Reporter?.UserId ?? i.Handler?.UserId;
        var initialAdminLogName = i.Logs.OrderBy(l => l.CreatedAt).FirstOrDefault()?.ByName;
        var reporterName = i.Reporter?.User?.FullName
            ?? (i.Handler?.User?.FullName != null ? $"{i.Handler.User.FullName} (Lễ tân)" : null)
            ?? initialAdminLogName;
        var equipmentCode = i.Equipment != null
            ? (!string.IsNullOrWhiteSpace(i.Equipment.Code) ? i.Equipment.Code : $"EQ-{i.Equipment.Id.ToString()[..6].ToUpper()}")
            : null;

        return new(
            i.Id,
            i.EquipmentId,
            i.Equipment?.BranchId ?? Guid.Empty,
            i.ReportedBy ?? i.HandledBy ?? Guid.Empty,
            i.Description,
            ToFrontendReportStatus(i.Status),
            SchedulingHelpers.Utc(i.CreatedAt),
            i.Logs
                .OrderBy(l => l.CreatedAt)
                .Select(l => new EquipmentReportUpdateDto(
                    SchedulingHelpers.Utc(l.CreatedAt),
                    l.StaffId ?? Guid.Empty,
                    l.Note,
                    ToFrontendReportStatus(l.StatusAfter),
                    !string.IsNullOrWhiteSpace(l.ByName) ? l.ByName : l.Staff?.User?.FullName
                ))
                .ToList(),
            reporterName,
            reporterUserId,
            i.Equipment?.Name,
            equipmentCode
        );
    }

    private static string ToFrontendEquipmentStatus(EquipmentStatus s) => s switch
    {
        EquipmentStatus.Operational => "active",
        EquipmentStatus.UnderMaintenance => "repairing",
        EquipmentStatus.Broken => "broken",
        EquipmentStatus.Decommissioned => "retired",
        _ => "active"
    };

    private static EquipmentStatus ParseEquipmentStatus(string s) => s.Trim().ToLowerInvariant() switch
    {
        "active" or "operational" => EquipmentStatus.Operational,
        "repairing" or "undermaintenance" => EquipmentStatus.UnderMaintenance,
        "broken" => EquipmentStatus.Broken,
        "retired" or "decommissioned" => EquipmentStatus.Decommissioned,
        _ => throw new ValidationException($"Trạng thái thiết bị không hợp lệ: {s}")
    };

    private static string ToFrontendReportStatus(IssueStatus s) => s switch
    {
        IssueStatus.Open => "pending",
        IssueStatus.Investigating => "in_progress",
        IssueStatus.Fixed => "resolved",
        IssueStatus.Closed => "rejected",
        _ => "pending"
    };

    private static IssueStatus ParseIssueStatus(string s) => s.Trim().ToLowerInvariant() switch
    {
        "pending" or "open" => IssueStatus.Open,
        "in_progress" or "investigating" => IssueStatus.Investigating,
        "resolved" or "fixed" => IssueStatus.Fixed,
        "rejected" or "closed" => IssueStatus.Closed,
        _ => throw new ValidationException($"Trạng thái sự cố không hợp lệ: {s}")
    };
}
