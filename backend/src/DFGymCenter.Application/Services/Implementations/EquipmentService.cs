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

        var branchExists = await _branchRepository.ExistsAsync(dto.BranchId, ct);
        if (!branchExists)
            throw new NotFoundException("Chi nhánh không tồn tại.");

        var eq = new Equipment
        {
            BranchId = dto.BranchId,
            Name = dto.Name.Trim(),
            Type = dto.Category.Trim(),
            Status = EquipmentStatus.Operational,
            CreatedAt = DateTime.UtcNow
        };
        eq.Code = !string.IsNullOrWhiteSpace(dto.Code)
            ? dto.Code.Trim().ToUpperInvariant()
            : $"EQ-{eq.Id.ToString()[..6].ToUpper()}";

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

        var branchExists = await _branchRepository.ExistsAsync(dto.BranchId, ct);
        if (!branchExists)
            throw new NotFoundException("Chi nhánh không tồn tại.");

        if (!string.IsNullOrWhiteSpace(dto.Status))
        {
            var nextStatus = ParseEquipmentStatus(dto.Status);
            if (eq.Status == EquipmentStatus.Decommissioned && nextStatus != EquipmentStatus.Decommissioned)
                throw new ValidationException("Thiết bị đã thanh lý, không thể thay đổi trạng thái khác.");

            eq.Status = nextStatus;
        }

        eq.BranchId = dto.BranchId;
        eq.Name = dto.Name.Trim();
        eq.Type = dto.Category.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Code))
            eq.Code = dto.Code.Trim().ToUpperInvariant();
        else if (string.IsNullOrWhiteSpace(eq.Code))
            eq.Code = $"EQ-{eq.Id.ToString()[..6].ToUpper()}";

        _equipmentRepository.Update(eq);
        await _unitOfWork.SaveChangesAsync(ct);

        return MapEquipment(eq);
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

        eq.Status = ParseEquipmentStatus(status);
        _equipmentRepository.Update(eq);
        await _unitOfWork.SaveChangesAsync(ct);

        return MapEquipment(eq);
    }

    public async Task<IEnumerable<EquipmentReportDto>> GetReportsAsync(
        Guid? equipmentId,
        Guid? branchId,
        Guid? userId = null,
        string? userRole = null,
        CancellationToken ct = default)
    {
        var effectiveBranchId = await ResolveBranchForOperatorAsync(userId, userRole, branchId, ct);
        var issues = await _equipmentIssueRepository.GetReportsWithDetailsAsync(equipmentId, effectiveBranchId, ct);
        return issues.Select(MapReport);
    }

    public async Task<EquipmentReportDto> CreateReportAsync(Guid userId, string userRole, CreateEquipmentReportDto dto, CancellationToken ct = default)
    {
        var eq = await _equipmentRepository.GetByIdAsync(dto.EquipmentId, ct)
            ?? throw new NotFoundException("Thiết bị không tồn tại.");

        var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, ct);
        var staff = member == null ? await _staffRepository.GetByUserIdWithUserAsync(userId, ct) : null;
        var isAdmin = userRole.Equals("ADMIN", StringComparison.OrdinalIgnoreCase);

        if (member == null && staff == null && !isAdmin)
            throw new ValidationException("Tài khoản không có quyền gửi phản ánh sự cố thiết bị.");

        if (staff != null && staff.BranchId != eq.BranchId)
            throw new UnauthorizedAccessException("Bạn chỉ có thể ghi nhận sự cố thiết bị tại chi nhánh của mình.");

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
        await _equipmentIssueRepository.AddAsync(issue, ct);

        if (member == null && staff == null && isAdmin)
        {
            var adminUser = await _userRepository.GetByIdAsync(userId, ct);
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
            await _equipmentIssueRepository.AddLogAsync(initialLog, ct);
            issue.Logs.Add(initialLog);
        }

        var branchStaffUserIds = (await _staffRepository.GetStaffUserIdsByBranchIdAsync(eq.BranchId, ct))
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
            }, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        issue.Equipment = eq;
        issue.Reporter = member;
        issue.Handler = member == null ? staff : null;
        return MapReport(issue);
    }

    public async Task<EquipmentReportDto?> UpdateReportStatusAsync(
        Guid reportId,
        Guid userId,
        string userRole,
        UpdateReportStatusDto dto,
        CancellationToken ct = default)
    {
        var issue = await _equipmentIssueRepository.GetByIdWithDetailsAsync(reportId, ct);
        if (issue == null) return null;

        var staff = await _staffRepository.GetByUserIdWithUserAsync(userId, ct);

        if (userRole.Equals("Staff", StringComparison.OrdinalIgnoreCase) ||
            userRole.Equals("Receptionist", StringComparison.OrdinalIgnoreCase))
        {
            if (staff == null || staff.BranchId != issue.Equipment.BranchId)
                throw new UnauthorizedAccessException("Bạn chỉ có thể xử lý sự cố thiết bị tại chi nhánh của mình.");
        }

        if (issue.Status == IssueStatus.Fixed || issue.Status == IssueStatus.Closed)
            throw new ValidationException("Phiếu báo hỏng này đã hoàn tất xử lý.");

        var nextStatus = ParseIssueStatus(dto.Status);
        issue.Status = nextStatus;

        var isAdmin = userRole.Equals("ADMIN", StringComparison.OrdinalIgnoreCase);
        var actorName = staff?.User?.FullName;
        if (string.IsNullOrWhiteSpace(actorName))
        {
            var actorUser = await _userRepository.GetByIdAsync(userId, ct);
            actorName = !string.IsNullOrWhiteSpace(actorUser?.FullName)
                ? (isAdmin ? $"{actorUser.FullName} (Admin)" : actorUser.FullName)
                : (isAdmin ? "Quản trị viên (Admin)" : "Nhân viên");
        }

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
        await _equipmentIssueRepository.AddLogAsync(log, ct);
        if (!issue.Logs.Contains(log))
            issue.Logs.Add(log);

        issue.Equipment.Status = nextStatus switch
        {
            IssueStatus.Investigating => EquipmentStatus.UnderMaintenance,
            IssueStatus.Fixed => EquipmentStatus.Operational,
            IssueStatus.Closed => EquipmentStatus.Operational,
            _ => EquipmentStatus.Broken
        };

        Guid? notifyMemberUserId = null;
        string? notifyTitle = null;
        string? notifyContent = null;

        if ((nextStatus == IssueStatus.Fixed || nextStatus == IssueStatus.Closed) && issue.ReportedBy.HasValue)
        {
            var reporterUserId = issue.Reporter?.UserId
                ?? (await _memberRepository.GetByIdOrUserIdWithDetailsAsync(issue.ReportedBy.Value, ct))?.UserId;

            if (reporterUserId.HasValue && reporterUserId.Value != Guid.Empty)
            {
                var statusLabel = nextStatus == IssueStatus.Fixed ? "đã được khắc phục" : "đã được đóng";
                var noteInfo = string.IsNullOrWhiteSpace(dto.Note) ? string.Empty : $" Ghi chú: {dto.Note.Trim()}";
                notifyMemberUserId = reporterUserId.Value;
                notifyTitle = "Cập nhật xử lý sự cố thiết bị";
                notifyContent = $"Phản ánh sự cố thiết bị '{issue.Equipment.Name}' của bạn {statusLabel}.{noteInfo}";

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
                }, ct);
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);


        return MapReport(issue);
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
