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

    public async Task<IEnumerable<EquipmentDto>> GetAllAsync(Guid? branchId, CancellationToken ct = default)
    {
        var list = await _equipmentRepository.GetAllByBranchAsync(branchId, ct);
        return list.Select(MapEquipment);
    }

    public async Task<EquipmentDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var eq = await _equipmentRepository.GetByIdAsync(id, ct);
        return eq == null ? null : MapEquipment(eq);
    }

    public async Task<EquipmentDto> CreateAsync(CreateEquipmentDto dto, CancellationToken ct = default)
    {
        var branchExists = await _branchRepository.ExistsAsync(dto.BranchId, ct);
        if (!branchExists)
            throw new NotFoundException("Chi nhánh không tồn tại.");

        var eq = new Equipment
        {
            BranchId = dto.BranchId,
            Code = $"EQ-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            Name = dto.Name.Trim(),
            Type = dto.Category.Trim(),
            Status = EquipmentStatus.Operational,
            CreatedAt = DateTime.UtcNow
        };

        await _equipmentRepository.AddAsync(eq, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return MapEquipment(eq);
    }

    public async Task<EquipmentDto?> UpdateAsync(Guid id, UpdateEquipmentDto dto, CancellationToken ct = default)
    {
        var eq = await _equipmentRepository.GetByIdAsync(id, ct);
        if (eq == null) return null;

        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new ValidationException("Tên thiết bị không được để trống.");
        if (string.IsNullOrWhiteSpace(dto.Category))
            throw new ValidationException("Loại thiết bị không được để trống.");

        if (dto.BranchId.HasValue && dto.BranchId.Value != Guid.Empty && dto.BranchId.Value != eq.BranchId)
        {
            var branchExists = await _branchRepository.ExistsAsync(dto.BranchId.Value, ct);
            if (!branchExists)
                throw new NotFoundException("Chi nhánh không tồn tại.");
            eq.BranchId = dto.BranchId.Value;
        }

        eq.Name = dto.Name.Trim();
        eq.Type = dto.Category.Trim();
        _equipmentRepository.Update(eq);
        await _unitOfWork.SaveChangesAsync(ct);

        return MapEquipment(eq);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var eq = await _equipmentRepository.GetByIdAsync(id, ct);
        if (eq == null) return false;

        if (await _equipmentIssueRepository.HasActiveIssuesAsync(id, null, ct))
            throw new ValidationException("Thiết bị đang có phản ánh sự cố chưa xử lý xong. Vui lòng đóng sự cố trước khi xóa hoặc thanh lý.");

        if (await _equipmentIssueRepository.AnyByEquipmentIdAsync(id, ct))
        {
            eq.Status = EquipmentStatus.Decommissioned;
            _equipmentRepository.Update(eq);
        }
        else
        {
            _equipmentRepository.Delete(eq);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    public async Task<EquipmentDto?> UpdateStatusAsync(
        Guid id,
        string status,
        Guid? userId = null,
        string? userRole = null,
        CancellationToken ct = default)
    {
        var eq = await _equipmentRepository.GetByIdAsync(id, ct);
        if (eq == null) return null;

        if (userId.HasValue && (string.Equals(userRole, "Staff", StringComparison.OrdinalIgnoreCase)
            || string.Equals(userRole, "Receptionist", StringComparison.OrdinalIgnoreCase)))
        {
            var staff = await _staffRepository.GetByUserIdWithUserAsync(userId.Value, ct);
            if (staff == null || staff.BranchId != eq.BranchId)
                throw new UnauthorizedAccessException("Bạn chỉ được cập nhật thiết bị thuộc chi nhánh mình phụ trách.");
        }

        var nextStatus = ParseEquipmentStatus(status);
        if (nextStatus == eq.Status)
            throw new ValidationException("Thiết bị đang ở trạng thái này.");

        if (eq.Status == EquipmentStatus.Decommissioned)
            throw new ValidationException("Thiết bị đã thanh lý, không thể thay đổi trạng thái.");

        if (eq.Status == EquipmentStatus.Operational && nextStatus == EquipmentStatus.Decommissioned)
            throw new ValidationException("Không thể thanh lý trực tiếp thiết bị đang hoạt động tốt; vui lòng chuyển sang Đang sửa hoặc Hỏng trước.");

        if (eq.Status == EquipmentStatus.Broken && nextStatus == EquipmentStatus.Operational)
            throw new ValidationException("Thiết bị đang hỏng không thể chuyển thẳng sang Hoạt động tốt; vui lòng chuyển sang Đang sửa hoặc hoàn tất phiếu sự cố.");

        if (eq.Status == EquipmentStatus.UnderMaintenance && nextStatus == EquipmentStatus.Broken)
            throw new ValidationException("Thiết bị đang sửa không thể chuyển ngược về trạng thái Hỏng; vui lòng hoàn tất về Hoạt động tốt hoặc chuyển Thanh lý.");

        if (nextStatus == EquipmentStatus.Operational)
        {
            var hasActiveIssues = await _equipmentIssueRepository.HasActiveIssuesAsync(eq.Id, null, ct);
            if (hasActiveIssues)
                throw new ValidationException("Thiết bị đang có phản ánh sự cố chưa xử lý xong. Vui lòng cập nhật hoàn tất hoặc đóng phiếu sự cố trước khi đưa vào hoạt động.");
        }

        if (nextStatus == EquipmentStatus.Decommissioned)
        {
            var activeIssues = await _equipmentIssueRepository.GetActiveByEquipmentIdAsync(eq.Id, ct);
            foreach (var activeIssue in activeIssues)
            {
                activeIssue.Status = IssueStatus.Closed;
                _equipmentIssueRepository.Update(activeIssue);
            }
        }

        eq.Status = nextStatus;
        _equipmentRepository.Update(eq);
        await _unitOfWork.SaveChangesAsync(ct);

        return MapEquipment(eq);
    }

    public async Task<IEnumerable<EquipmentReportDto>> GetReportsAsync(Guid? equipmentId, Guid? branchId, CancellationToken ct = default)
    {
        var issues = await _equipmentIssueRepository.GetReportsWithDetailsAsync(equipmentId, branchId, ct);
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

        if (string.IsNullOrWhiteSpace(dto.Description))
            throw new ValidationException("Vui lòng nhập mô tả sự cố.");

        if (eq.Status == EquipmentStatus.Decommissioned)
            throw new ValidationException("Thiết bị đã thanh lý, không thể gửi phản ánh sự cố.");

        if (eq.Status == EquipmentStatus.UnderMaintenance)
            throw new ValidationException("Thiết bị đang trong quá trình bảo trì/sửa chữa.");

        if (eq.Status == EquipmentStatus.Broken || await _equipmentIssueRepository.HasActiveIssuesAsync(eq.Id, null, ct))
            throw new ValidationException("Thiết bị đã được ghi nhận sự cố và đang chờ xử lý.");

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

        if (branchStaffUserIds.Count > 0)
        {
            await _realtimeNotifier.NotifyUsersAsync(branchStaffUserIds, notifTitle, notifContent, ct);
        }

        issue.Equipment = eq;
        issue.Reporter = member;
        issue.Handler = staff;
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

        var nextStatus = ParseIssueStatus(dto.Status);

        if (issue.Status == IssueStatus.Fixed || issue.Status == IssueStatus.Closed)
            throw new ValidationException("Phiếu phản ánh sự cố đã kết thúc, không thể thay đổi trạng thái.");

        if (nextStatus == issue.Status)
            throw new ValidationException("Phiếu phản ánh đang ở trạng thái này.");

        if (issue.Status == IssueStatus.Investigating && nextStatus == IssueStatus.Open)
            throw new ValidationException("Phiếu đang xử lý không thể quay lại trạng thái Chờ xử lý.");

        if ((nextStatus == IssueStatus.Fixed || nextStatus == IssueStatus.Closed) && string.IsNullOrWhiteSpace(dto.Note))
            throw new ValidationException("Vui lòng nhập ghi chú kết quả xử lý trước khi hoàn tất hoặc không xác nhận sự cố.");

        if (issue.Equipment.Status == EquipmentStatus.Decommissioned)
            throw new ValidationException("Thiết bị đã thanh lý, không thể tiếp tục cập nhật phiếu sự cố.");

        issue.Status = nextStatus;

        var actorUser = await _userRepository.GetByIdAsync(userId, ct);
        var byName = staff?.User?.FullName ?? actorUser?.FullName ?? "Quản trị viên";
        issue.HandledBy = staff?.Id;
        var log = new EquipmentIssueLog
        {
            IssueId = issue.Id,
            StaffId = staff?.Id,
            ByName = byName,
            Note = dto.Note?.Trim() ?? string.Empty,
            StatusAfter = nextStatus,
            CreatedAt = DateTime.UtcNow
        };
        await _equipmentIssueRepository.AddLogAsync(log, ct);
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
                    issue.Id,
                    ct);
                if (!hasOtherActiveIssues)
                    issue.Equipment.Status = EquipmentStatus.Operational;
            }
            else
            {
                issue.Equipment.Status = EquipmentStatus.Broken;
            }
        }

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

        if (notifyMemberUserId.HasValue)
        {
            await _realtimeNotifier.NotifyUsersAsync(new[] { notifyMemberUserId.Value }, notifyTitle, notifyContent, ct);
        }

        return MapReport(issue);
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

    private static EquipmentReportDto MapReport(EquipmentIssue i) => new(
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
                !string.IsNullOrWhiteSpace(l.ByName)
                    ? l.ByName
                    : (l.Staff?.User?.FullName ?? "Nhân viên")
            ))
            .ToList(),
        i.Reporter?.User?.FullName ?? i.Handler?.User?.FullName ?? "Nhân viên"
    );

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
