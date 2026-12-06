using System.Data;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Application.Services.Implementations;

/// <summary>
/// Service điều phối toàn bộ nghiệp vụ Access Control (Check-in / Check-out,
/// kiểm tra điều kiện gói tập & Freeze, quyền tập chéo chi nhánh, tự động gắn booking lớp/PT
/// và tự động check-out cuối ngày).
/// </summary>
public class CheckinService : ICheckinService
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private readonly IAppDbContext _context;
    private readonly ICheckinRepository _checkinRepository;
    private readonly IMemberCardRepository _memberCardRepository;
    private readonly IMemberRepository _memberRepository;
    private readonly IMembershipRepository _membershipRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly IBranchRepository _branchRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly IFreezeRequestRepository _freezeRequestRepository;
    private readonly IEquipmentIssueRepository _equipmentIssueRepository;
    private readonly ISystemSettingService _settingService;
    private readonly IUnitOfWork _unitOfWork;

    public CheckinService(
        IAppDbContext context,
        ICheckinRepository checkinRepository,
        IMemberCardRepository memberCardRepository,
        IMemberRepository memberRepository,
        IMembershipRepository membershipRepository,
        IBookingRepository bookingRepository,
        IBranchRepository branchRepository,
        IStaffRepository staffRepository,
        IFreezeRequestRepository freezeRequestRepository,
        IEquipmentIssueRepository equipmentIssueRepository,
        ISystemSettingService settingService,
        IUnitOfWork unitOfWork)
    {
        _context = context;
        _checkinRepository = checkinRepository;
        _memberCardRepository = memberCardRepository;
        _memberRepository = memberRepository;
        _membershipRepository = membershipRepository;
        _bookingRepository = bookingRepository;
        _branchRepository = branchRepository;
        _staffRepository = staffRepository;
        _freezeRequestRepository = freezeRequestRepository;
        _equipmentIssueRepository = equipmentIssueRepository;
        _settingService = settingService;
        _unitOfWork = unitOfWork;
    }
    public async Task<CheckinOperationResultDto> CheckInByCardAsync(
        CardCheckinRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.CardCode))
            throw new ValidationException("Mã thẻ / QR không được để trống.");

        var branch = await _branchRepository.GetByIdAsync(request.BranchId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy chi nhánh với mã: {request.BranchId}");

        if (!branch.IsActive || !branch.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
        {
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = "BRANCH_INACTIVE",
                Message = $"Chi nhánh {branch.Name} hiện đang tạm ngưng hoạt động."
            };
        }

        var card = await _memberCardRepository.GetByCardCodeAsync(request.CardCode, cancellationToken);
        if (card == null)
        {
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = "CARD_INVALID",
                CardCode = request.CardCode.Trim().ToUpperInvariant(),
                Message = "Không nhận diện được mã thẻ / QR trên hệ thống."
            };
        }

        if (!card.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
        {
            var latestMs = card.Member.Memberships.OrderByDescending(m => m.EndDate).FirstOrDefault();
            var normalizedStatus = card.Status.ToUpperInvariant();
            var isLost = normalizedStatus == "LOST";
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = isLost ? "CARD_LOST" : "CARD_LOCKED",
                MemberId = card.Member.Id,
                MemberName = card.Member.User.FullName,
                CardCode = card.CardCode,
                CardStatus = normalizedStatus,
                PlanName = latestMs?.Plan?.Name,
                MembershipStatus = latestMs?.Status.ToString().ToUpperInvariant(),
                PlanEndDate = SchedulingHelpers.Utc(latestMs?.EndDate),
                Message = isLost
                    ? $"Thẻ {card.CardCode} đã được báo MẤT (LOST) và vô hiệu hóa. Vui lòng liên hệ lễ tân để check-in thủ công hoặc cấp lại thẻ mới."
                    : $"Thẻ {card.CardCode} đang bị KHÓA ({normalizedStatus}) nên không thể quét cổng. Vui lòng liên hệ lễ tân để hỗ trợ."
            };
        }

        var recentCheckin = await _checkinRepository.GetRecentCheckinAsync(
            card.MemberId,
            DateTime.UtcNow.AddSeconds(-30),
            cancellationToken);
        if (recentCheckin != null && recentCheckin.BranchId == branch.Id)
        {
            var latestMs = card.Member.Memberships.OrderByDescending(m => m.EndDate).FirstOrDefault();
            return BuildDenied(
                card.Member,
                card,
                latestMs,
                "DOUBLE_SCAN",
                $"Thẻ {card.CardCode} vừa được quét check-in trước đó chưa đầy 30 giây. Vui lòng đợi giây lát.");
        }

        var method = request.Method.Equals("Card", StringComparison.OrdinalIgnoreCase)
            ? CheckinMethod.Card
            : CheckinMethod.QR;

        return await ValidateAndCreateCheckinAsync(
            card.Member,
            branch,
            card,
            method,
            recordedByStaffId: null,
            note: null,
            cancellationToken);
    }

    public async Task<CheckinOperationResultDto> CheckInManualAsync(
        ManualCheckinRequest request,
        Guid staffUserId,
        CancellationToken cancellationToken = default)
    {
        var reasonText = !string.IsNullOrWhiteSpace(request.Reason) ? request.Reason : request.Note;
        if (string.IsNullOrWhiteSpace(reasonText))
            throw new ValidationException("Vui lòng nhập lý do check-in thủ công.");

        var (operatorUser, branch) = await ValidateOperatorAndBranchAsync(
            staffUserId,
            request.BranchId,
            requireBranch: true,
            requireActiveBranch: false,
            cancellationToken);

        if (!branch!.IsActive || !branch.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
        {
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = "BRANCH_INACTIVE",
                Message = $"Chi nhánh {branch.Name} hiện đang tạm ngưng hoạt động."
            };
        }

        var member = await _memberRepository.GetByIdOrUserIdWithDetailsAsync(request.MemberId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy hội viên với mã: {request.MemberId}");

        return await ValidateAndCreateCheckinAsync(
            member,
            branch,
            card: null,
            CheckinMethod.Manual,
            recordedByStaffId: operatorUser.Staff?.Id,
            note: reasonText.Trim(),
            cancellationToken);
    }
    public async Task<CheckinOperationResultDto> CheckOutByCardAsync(
        CardCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.CardCode))
            throw new ValidationException("Mã thẻ / QR không được để trống.");

        var card = await _memberCardRepository.GetByCardCodeAsync(request.CardCode, cancellationToken);
        if (card == null)
        {
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = "CARD_INVALID",
                Message = "Không nhận diện được mã thẻ / QR."
            };
        }

        if (!card.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
        {
            var latestMs = card.Member.Memberships.OrderByDescending(m => m.EndDate).FirstOrDefault();
            var normalizedStatus = card.Status.ToUpperInvariant();
            var isLost = normalizedStatus == "LOST";
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = isLost ? "CARD_LOST" : "CARD_LOCKED",
                MemberId = card.Member.Id,
                MemberName = card.Member.User.FullName,
                CardCode = card.CardCode,
                CardStatus = normalizedStatus,
                PlanName = latestMs?.Plan?.Name,
                MembershipStatus = latestMs?.Status.ToString().ToUpperInvariant(),
                PlanEndDate = SchedulingHelpers.Utc(latestMs?.EndDate),
                Message = isLost
                    ? $"Thẻ {card.CardCode} đã được báo MẤT (LOST) và vô hiệu hóa. Vui lòng liên hệ lễ tân."
                    : $"Thẻ {card.CardCode} đang bị KHÓA ({normalizedStatus}) nên không thể check-out qua Kiosk."
            };
        }

        var openCheckin = await _checkinRepository.GetOpenCheckinByMemberIdAsync(card.MemberId, cancellationToken);
        if (openCheckin == null)
        {
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = "NO_OPEN_CHECKIN",
                MemberId = card.MemberId,
                MemberName = card.Member.User.FullName,
                CardCode = card.CardCode,
                CardStatus = card.Status.ToUpperInvariant(),
                Message = "Hội viên chưa check-in hoặc đã check-out trước đó."
            };
        }

        if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty && openCheckin.BranchId != request.BranchId.Value)
        {
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = "WRONG_BRANCH",
                MemberId = card.MemberId,
                MemberName = card.Member.User.FullName,
                CardCode = card.CardCode,
                CardStatus = card.Status.ToUpperInvariant(),
                Message = $"Hội viên đang có mặt tại {openCheckin.Branch?.Name ?? "chi nhánh khác"}. Vui lòng check-out đúng chi nhánh hoặc liên hệ lễ tân."
            };
        }

        var elapsedSeconds = (DateTime.UtcNow - SchedulingHelpers.Utc(openCheckin.CheckInAt)).TotalSeconds;
        if (elapsedSeconds < 30)
        {
            var remainSec = Math.Max(1, (int)Math.Ceiling(30 - elapsedSeconds));
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = "CHECKOUT_TOO_SOON",
                MemberId = card.MemberId,
                MemberName = card.Member.User.FullName,
                CardCode = card.CardCode,
                CardStatus = card.Status.ToUpperInvariant(),
                Checkin = MapToDto(openCheckin),
                Message = $"Vừa mới check-in tại cổng. Vui lòng chờ thêm {remainSec} giây trước khi check-out."
            };
        }

        return await CompleteCheckoutAsync(openCheckin, cancellationToken);
    }

    public async Task<CheckinOperationResultDto> CheckOutByIdAsync(
        Guid checkinId,
        Guid staffUserId,
        CancellationToken cancellationToken = default)
    {
        var checkin = await _checkinRepository.GetByIdWithDetailsAsync(checkinId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy lượt check-in với mã: {checkinId}");

        var (_, branch) = await ValidateOperatorAndBranchAsync(
            staffUserId,
            checkin.BranchId,
            requireBranch: true,
            requireActiveBranch: false,
            cancellationToken);

        if (!branch!.IsActive || !branch.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
        {
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = "BRANCH_INACTIVE",
                MemberId = checkin.MemberId,
                MemberName = checkin.Member.User.FullName,
                Checkin = MapToDto(checkin),
                Message = $"Chi nhánh {branch.Name} hiện đang tạm ngưng hoạt động."
            };
        }

        if (checkin.CheckOutAt.HasValue)
        {
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = "ALREADY_CHECKED_OUT",
                MemberId = checkin.MemberId,
                MemberName = checkin.Member.User.FullName,
                Checkin = MapToDto(checkin),
                Message = "Lượt check-in này đã được check-out trước đó."
            };
        }

        return await CompleteCheckoutAsync(checkin, cancellationToken);
    }

    public async Task<CheckinOperationResultDto> CheckOutManualAsync(
        ManualCheckoutRequest request,
        Guid staffUserId,
        CancellationToken cancellationToken = default)
    {
        var member = await _memberRepository.GetByIdOrUserIdWithDetailsAsync(request.MemberId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy hội viên với mã: {request.MemberId}");

        var openCheckin = await _checkinRepository.GetOpenCheckinByMemberIdAsync(member.Id, cancellationToken);
        if (openCheckin == null)
        {
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = "NO_OPEN_CHECKIN",
                MemberId = member.Id,
                MemberName = member.User.FullName,
                Message = "Hội viên hiện không có lượt check-in nào đang mở."
            };
        }

        var (_, branch) = await ValidateOperatorAndBranchAsync(
            staffUserId,
            openCheckin.BranchId,
            requireBranch: true,
            requireActiveBranch: false,
            cancellationToken);

        if (!branch!.IsActive || !branch.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
        {
            return new CheckinOperationResultDto
            {
                Allowed = false,
                Action = "DENIED",
                DenyCode = "BRANCH_INACTIVE",
                MemberId = member.Id,
                MemberName = member.User.FullName,
                Checkin = MapToDto(openCheckin),
                Message = $"Chi nhánh {branch.Name} hiện đang tạm ngưng hoạt động."
            };
        }

        return await CompleteCheckoutAsync(openCheckin, cancellationToken);
    }

    public async Task<IReadOnlyList<CheckinDto>> GetActiveCheckinsAsync(
        Guid? branchId,
        bool includeSensitive = false,
        CancellationToken cancellationToken = default)
    {
        var active = await _checkinRepository.GetActiveCheckinsAsync(branchId, cancellationToken);
        return active.Select(c => MapToDto(c, includeSensitive)).ToList();
    }

    public async Task<IReadOnlyList<CheckinDto>> GetHistoryAsync(
        Guid staffUserId,
        Guid? branchId,
        string? method,
        DateTime? date,
        DateTime? fromDate,
        DateTime? toDate,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var (_, effectiveBranch) = await ValidateOperatorAndBranchAsync(
            staffUserId,
            branchId,
            requireBranch: false,
            requireActiveBranch: true,
            cancellationToken);

        CheckinMethod? parsedMethod = null;
        if (!string.IsNullOrWhiteSpace(method) && !method.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse<CheckinMethod>(method, ignoreCase: true, out var m))
                parsedMethod = m;
        }

        if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
            throw new ValidationException("Ngày bắt đầu không được lớn hơn ngày kết thúc.");

        DateTime? fromUtc = null;
        DateTime? toUtc = null;
        if (fromDate.HasValue || toDate.HasValue)
        {
            fromUtc = fromDate?.Date.Subtract(VietnamOffset);
            toUtc = toDate?.Date.AddDays(1).Subtract(VietnamOffset);
        }
        else if (date.HasValue)
        {
            var startLocal = date.Value.Date;
            fromUtc = startLocal.Subtract(VietnamOffset);
            toUtc = startLocal.AddDays(1).Subtract(VietnamOffset);
        }

        var list = await _checkinRepository.GetHistoryAsync(
            effectiveBranch?.Id,
            memberId: null,
            parsedMethod,
            fromUtc,
            toUtc,
            search,
            take: 200,
            cancellationToken);

        return list.Select(MapToDto).ToList();
    }

    public async Task<IReadOnlyList<CheckinDto>> GetMyHistoryAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var member = await _memberRepository.GetByUserIdAsync(currentUserId, cancellationToken);
        if (member == null) return Array.Empty<CheckinDto>();

        var list = await _checkinRepository.GetHistoryAsync(
            branchId: null,
            memberId: member.Id,
            method: null,
            fromDateUtc: null,
            toDateUtc: null,
            search: null,
            take: 50,
            cancellationToken);

        return list.Select(MapToDto).ToList();
    }

    public async Task<StaffDashboardDto> GetStaffDashboardAsync(
        Guid staffUserId,
        Guid? overrideBranchId = null,
        CancellationToken cancellationToken = default)
    {
        var (_, branch) = await ValidateOperatorAndBranchAsync(
            staffUserId,
            overrideBranchId,
            requireBranch: false,
            requireActiveBranch: false,
            cancellationToken);

        branch ??= (await _branchRepository.GetAllAsync(cancellationToken)).FirstOrDefault();

        if (branch == null)
            throw new NotFoundException("Không tìm thấy chi nhánh làm việc cho lễ tân.");

        var active = await _checkinRepository.GetActiveCheckinsAsync(branch.Id, cancellationToken);

        var todayLocal = DateTime.UtcNow.Add(VietnamOffset).Date;
        var fromUtc = todayLocal.Subtract(VietnamOffset);
        var toUtc = todayLocal.AddDays(1).Subtract(VietnamOffset);

        var todayHistory = await _checkinRepository.GetHistoryAsync(
            branch.Id,
            memberId: null,
            method: null,
            fromUtc,
            toUtc,
            search: null,
            take: 500,
            cancellationToken);

        var pendingFreezeCount = await _freezeRequestRepository.CountPendingAsync(branch.Id, cancellationToken);
        var openIssueCount = await _equipmentIssueRepository.CountOpenByBranchAsync(branch.Id, cancellationToken);

        return new StaffDashboardDto
        {
            BranchId = branch.Id,
            BranchName = branch.Name,
            OperatingHours = branch.OperatingHours,
            PresentCount = active.Count,
            TodayCheckinCount = todayHistory.Count,
            TodayManualCheckinCount = todayHistory.Count(c => c.Method == CheckinMethod.Manual),
            PendingFreezeCount = pendingFreezeCount,
            OpenEquipmentIssueCount = openIssueCount,
            PresentMembers = active.Select(MapToDto).ToList()
        };
    }

    public async Task<int> AutoCheckoutExpiredSessionsAsync(CancellationToken cancellationToken = default)
    {
        var openCheckins = await _checkinRepository.GetAllOpenCheckinsWithBranchAsync(cancellationToken);
        if (openCheckins.Count == 0) return 0;

        var globalAutoCheckoutRaw = await _settingService.GetValueAsync("AUTO_CHECKOUT_TIME", string.Empty, null, cancellationToken);
        TimeSpan? globalAutoCheckoutTime = TimeSpan.TryParse(globalAutoCheckoutRaw, out var parsedGlobal) ? parsedGlobal : null;

        var branchAutoCheckoutCache = new Dictionary<Guid, TimeSpan?>();
        var nowUtc = DateTime.UtcNow;
        var nowLocal = nowUtc.Add(VietnamOffset);
        var closedCount = 0;

        foreach (var checkin in openCheckins)
        {
            if (!branchAutoCheckoutCache.TryGetValue(checkin.BranchId, out var branchTime))
            {
                var branchRaw = await _settingService.GetValueAsync("AUTO_CHECKOUT_TIME", string.Empty, checkin.BranchId, cancellationToken);
                branchTime = TimeSpan.TryParse(branchRaw, out var parsedBranch) ? parsedBranch : globalAutoCheckoutTime;
                branchAutoCheckoutCache[checkin.BranchId] = branchTime;
            }

            var closeTime = branchTime ?? checkin.Branch?.CloseTime ?? new TimeSpan(22, 30, 0);
            var checkInLocal = SchedulingHelpers.Utc(checkin.CheckInAt).Add(VietnamOffset);

            var isFromPreviousDay = checkInLocal.Date < nowLocal.Date;
            var isPastCloseTimeToday = checkInLocal.Date == nowLocal.Date && nowLocal.TimeOfDay >= closeTime;

            if (isFromPreviousDay || isPastCloseTimeToday)
            {
                var expectedCloseUtc = DateTime.SpecifyKind(
                    checkInLocal.Date.Add(closeTime).Subtract(VietnamOffset),
                    DateTimeKind.Utc);
                var checkInUtc = SchedulingHelpers.Utc(checkin.CheckInAt);
                if (expectedCloseUtc < checkInUtc)
                {
                    expectedCloseUtc = checkInUtc.AddMinutes(1);
                }

                checkin.CheckOutAt = isFromPreviousDay && expectedCloseUtc < nowUtc ? expectedCloseUtc : nowUtc;
                checkin.IsAutoCheckout = true;
                checkin.Note = string.IsNullOrWhiteSpace(checkin.Note)
                    ? $"Tự động check-out lúc {closeTime:hh\\:mm}"
                    : $"{checkin.Note} | Tự động check-out lúc {closeTime:hh\\:mm}";
                _checkinRepository.Update(checkin);
                closedCount++;
            }
        }

        if (closedCount > 0)
            await _unitOfWork.SaveChangesAsync(cancellationToken);

        return closedCount;
    }

    // ================= DOTNET LEGACY COMPATIBILITY METHODS =================

    public async Task<CheckinDto> ScanAsync(CheckinScanRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.CardCode))
            throw new ValidationException("Card code is required");

        var card = await _memberCardRepository.GetByCardCodeAsync(request.CardCode.Trim(), cancellationToken)
            ?? throw new NotFoundException("Member card not found");

        if (!string.Equals(card.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException("Member card is not active");

        var member = await _memberRepository.GetByIdOrUserIdWithDetailsAsync(card.MemberId, cancellationToken)
            ?? throw new NotFoundException("Member profile not found");

        if (member.User.Status != UserStatus.Active)
            throw new ValidationException("Member account is locked");

        var branch = await _branchRepository.GetByIdAsync(request.BranchId, cancellationToken)
            ?? throw new NotFoundException("Branch not found");

        var now = DateTime.UtcNow;
        var recent = await _checkinRepository.GetRecentCheckinAsync(member.Id, now.AddSeconds(-30), cancellationToken);
        if (recent != null && recent.BranchId == request.BranchId)
            return MapToDto(recent);

        var openCheckin = await _checkinRepository.GetOpenCheckinByMemberIdAsync(member.Id, cancellationToken);
        if (openCheckin != null && openCheckin.BranchId == request.BranchId)
        {
            var outRes = await CompleteCheckoutAsync(openCheckin, cancellationToken);
            return outRes.Checkin!;
        }

        var inRes = await ValidateAndCreateCheckinAsync(member, branch, card, CheckinMethod.QR, null, null, cancellationToken);
        if (!inRes.Allowed || inRes.Checkin == null)
            throw new ValidationException(inRes.Message);

        return inRes.Checkin;
    }

    public async Task<CheckinDto> ManualAsync(
        ManualCheckinRequest request,
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .Include(u => u.Staff)
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy user");

        if (user.Role != UserRole.Staff && user.Role != UserRole.Admin)
            throw new ValidationException("Chỉ có staff hay admin mới có quyền.");

        var targetBranchId = request.BranchId ?? user.Staff?.BranchId ?? Guid.Empty;
        if (targetBranchId == Guid.Empty)
            throw new ValidationException("Không xác định được chi nhánh.");

        if (user.Role == UserRole.Staff && (user.Staff == null || user.Staff.BranchId != targetBranchId))
            throw new ValidationException("Staff chỉ quản lý checkin ở chi nhánh mình phụ trách.");

        var openCheckin = await _checkinRepository.GetOpenCheckinByMemberIdAsync(request.MemberId, cancellationToken);
        if (openCheckin != null && openCheckin.BranchId == targetBranchId)
        {
            var outRes = await CompleteCheckoutAsync(openCheckin, cancellationToken);
            return outRes.Checkin!;
        }

        var manualRes = await CheckInManualAsync(new ManualCheckinRequest
        {
            MemberId = request.MemberId,
            BranchId = targetBranchId,
            Reason = !string.IsNullOrWhiteSpace(request.Reason) ? request.Reason : (request.Note ?? "Check-in thủ công"),
            Note = request.Note
        }, currentUserId, cancellationToken);

        if (!manualRes.Allowed || manualRes.Checkin == null)
            throw new ValidationException(manualRes.Message);

        return manualRes.Checkin;
    }

    public async Task<int> GetOccupancyAsync(Guid branchId, CancellationToken cancellationToken = default)
    {
        var branchExists = await _branchRepository.ExistsAsync(branchId, cancellationToken);
        if (!branchExists) throw new NotFoundException("Branch not found");
        return await _checkinRepository.CountOpenCheckinByBranchAsync(branchId, cancellationToken);
    }

    // ================= SHARED CORE HELPERS =================

    private async Task<CheckinOperationResultDto> ValidateAndCreateCheckinAsync(
        Member member,
        Branch branch,
        MemberCard? card,
        CheckinMethod method,
        Guid? recordedByStaffId,
        string? note,
        CancellationToken cancellationToken)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var nowUtc = DateTime.UtcNow;
            var todayVn = nowUtc.Add(VietnamOffset).Date;
            var primaryCard = card ?? member.MemberCards.FirstOrDefault(c => c.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                ?? member.MemberCards.FirstOrDefault();

            if (member.User.Status == UserStatus.Locked)
            {
                return BuildDenied(member, primaryCard, null, "USER_LOCKED",
                    "Tài khoản hội viên đang bị khóa (LOCKED). Không thể check-in.");
            }

            var existingOpen = await _checkinRepository.GetOpenCheckinByMemberIdAsync(member.Id, ct);
            if (existingOpen != null)
            {
                return BuildDenied(member, primaryCard, null, "ALREADY_CHECKED_IN",
                    $"Hội viên đang có mặt tại {existingOpen.Branch.Name} (vào lúc {SchedulingHelpers.Utc(existingOpen.CheckInAt).Add(VietnamOffset):HH:mm}). Vui lòng check-out trước.");
            }

            var allMemberships = await _membershipRepository.GetByMemberIdWithPlanAndFreezeAsync(member.Id, ct);
            var gymMemberships = allMemberships
                .Where(m => m.Plan != null && !SchedulingHelpers.IsPtPlan(m.Plan.PlanType))
                .ToList();

            if (gymMemberships.Count == 0)
            {
                return BuildDenied(member, primaryCard, null, "NO_MEMBERSHIP",
                    "Hội viên chưa đăng ký gói tập nào. Vui lòng đăng ký gói tại quầy hoặc trên ứng dụng.");
            }

            var currentMembership = gymMemberships
                .Where(m =>
                    (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
                    ToVietnamDateOrDate(m.StartDate) <= todayVn &&
                    ToVietnamDateOrDate(m.EndDate) >= todayVn)
                .OrderByDescending(m => m.Status == MembershipStatus.Active)
                .ThenByDescending(m => m.EndDate)
                .FirstOrDefault()
                ?? gymMemberships.First();

            var isFrozenToday = currentMembership.Status == MembershipStatus.Frozen
                || currentMembership.FreezeRequests.Any(fr =>
                    fr.Status == FreezeRequestStatus.Approved &&
                    ToVietnamDateOrDate(fr.FromDate) <= todayVn &&
                    ToVietnamDateOrDate(fr.ToDate) >= todayVn);

            if (isFrozenToday)
            {
                return BuildDenied(member, primaryCard, currentMembership, "FROZEN",
                    $"Gói tập '{currentMembership.Plan.Name}' đang trong thời gian bảo lưu (Freeze). Không thể check-in.");
            }

            var startDateVn = ToVietnamDateOrDate(currentMembership.StartDate);
            var endDateVn = ToVietnamDateOrDate(currentMembership.EndDate);
            if (currentMembership.Status != MembershipStatus.Active
                || endDateVn < todayVn
                || startDateVn > todayVn)
            {
                return BuildDenied(member, primaryCard, currentMembership, "EXPIRED",
                    $"Gói tập '{currentMembership.Plan.Name}' đã hết hạn hoặc chưa đến ngày kích hoạt (HSD: {endDateVn:dd/MM/yyyy}).");
            }

            var allowedBranch = currentMembership.Plan.IsAllBranches
                || currentMembership.BranchId == branch.Id
                || currentMembership.Plan.PlanBranches.Any(pb => pb.BranchId == branch.Id);

            if (!allowedBranch)
            {
                return BuildDenied(member, primaryCard, currentMembership, "WRONG_BRANCH",
                    $"Gói tập '{currentMembership.Plan.Name}' không hỗ trợ tập chéo tại {branch.Name}.");
            }

            var eligibleBooking = await _bookingRepository.FindEligibleBookingForCheckinAsync(
                member.Id, branch.Id, nowUtc, ct);

            string? attendedSummary = null;
            if (eligibleBooking != null)
            {
                attendedSummary = eligibleBooking.Type == BookingType.Class && eligibleBooking.ClassSession != null
                    ? $"Lớp {eligibleBooking.ClassSession.GymClass.Name} ({SchedulingHelpers.Utc(eligibleBooking.ClassSession.StartAt).Add(VietnamOffset):HH:mm})"
                    : "Buổi tập PT 1-kèm-1";
            }

            // Bước E: Tạo bản ghi Checkin & lưu DB
            var checkin = new Checkin
            {
                MemberId = member.Id,
                BranchId = branch.Id,
                CardId = card?.Id,
                BookingId = eligibleBooking?.Id,
                RecordedBy = recordedByStaffId,
                Method = method,
                Note = note,
                CheckInAt = nowUtc,
                IsAutoCheckout = false
            };

            await _checkinRepository.AddAsync(checkin, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            var saved = await _checkinRepository.GetByIdWithDetailsAsync(checkin.Id, ct) ?? checkin;
            var successMsg = attendedSummary != null
                ? $"Check-in thành công! Đã ghi nhận vào cổng cho: {attendedSummary} (chờ HLV xác nhận điểm danh)."
                : $"Check-in thành công tại {branch.Name}. Chúc bạn tập luyện hiệu quả!";

            return new CheckinOperationResultDto
            {
                Allowed = true,
                Action = "CHECK_IN",
                Message = successMsg,
                Checkin = MapToDto(saved),
                MemberId = member.Id,
                MemberName = member.User.FullName,
                CardCode = primaryCard?.CardCode,
                CardStatus = primaryCard?.Status.ToUpperInvariant(),
                PlanName = currentMembership.Plan.Name,
                MembershipStatus = currentMembership.Status.ToString().ToUpperInvariant(),
                PlanEndDate = SchedulingHelpers.Utc(currentMembership.EndDate),
                AutoAttendedBooking = eligibleBooking != null,
                AttendedBookingSummary = attendedSummary
            };
        }, IsolationLevel.Serializable, cancellationToken);
    }

    private async Task<CheckinOperationResultDto> CompleteCheckoutAsync(
        Checkin openCheckin,
        CancellationToken cancellationToken)
    {
        openCheckin.CheckOutAt = DateTime.UtcNow;
        openCheckin.IsAutoCheckout = false;
        _checkinRepository.Update(openCheckin);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var mins = (int)Math.Max(1, Math.Round((openCheckin.CheckOutAt.Value - openCheckin.CheckInAt).TotalMinutes));
        var durationText = mins >= 60 ? $"{mins / 60} giờ {mins % 60} phút" : $"{mins} phút";

        return new CheckinOperationResultDto
        {
            Allowed = true,
            Action = "CHECK_OUT",
            Message = $"Check-out thành công! Thời lượng tập: {durationText}. Hẹn gặp lại!",
            Checkin = MapToDto(openCheckin),
            MemberId = openCheckin.MemberId,
            MemberName = openCheckin.Member?.User?.FullName,
            CardCode = openCheckin.Card?.CardCode
        };
    }

    private static CheckinOperationResultDto BuildDenied(
        Member member,
        MemberCard? card,
        Membership? membership,
        string denyCode,
        string message) => new()
    {
        Allowed = false,
        Action = "DENIED",
        DenyCode = denyCode,
        Message = message,
        MemberId = member.Id,
        MemberName = member.User.FullName,
        CardCode = card?.CardCode,
        CardStatus = card?.Status.ToUpperInvariant(),
        PlanName = membership?.Plan?.Name,
        MembershipStatus = membership?.Status.ToString().ToUpperInvariant(),
        PlanEndDate = SchedulingHelpers.Utc(membership?.EndDate)
    };

    private async Task<(User OperatorUser, Branch? Branch)> ValidateOperatorAndBranchAsync(
    Guid operatorUserId,
    Guid? requestedBranchId,
    bool requireBranch,
    bool requireActiveBranch,
    CancellationToken cancellationToken)
{
    var operatorUser = await _context.Users
        .AsNoTracking()
        .Include(u => u.Staff)
        .FirstOrDefaultAsync(u => u.Id == operatorUserId, cancellationToken)
        ?? throw new NotFoundException("Không tìm thấy tài khoản nhân sự thực hiện.");

    if (operatorUser.Role != UserRole.Staff && operatorUser.Role != UserRole.Admin)
        throw new ValidationException("Chỉ Lễ tân (Staff) hoặc Quản trị viên (Admin) mới có quyền thực hiện thao tác này.");

    Guid? effectiveBranchId;
    if (operatorUser.Role == UserRole.Staff)
    {
        if (operatorUser.Staff == null || operatorUser.Staff.BranchId == Guid.Empty)
            throw new ValidationException("Tài khoản Lễ tân chưa được phân công chi nhánh làm việc.");

        if (requestedBranchId.HasValue && requestedBranchId.Value != Guid.Empty && requestedBranchId.Value != operatorUser.Staff.BranchId)
            throw new ValidationException("Lễ tân chỉ được thao tác và xem dữ liệu thuộc chi nhánh mình phụ trách.");

        effectiveBranchId = operatorUser.Staff.BranchId;
    }
    else
    {
        effectiveBranchId = requestedBranchId.HasValue && requestedBranchId.Value != Guid.Empty
            ? requestedBranchId.Value
            : null;
    }

    if (requireBranch && !effectiveBranchId.HasValue)
        throw new ValidationException("Không xác định được chi nhánh thực hiện.");

    Branch? branch = null;
    if (effectiveBranchId.HasValue)
    {
        branch = await _branchRepository.GetByIdAsync(effectiveBranchId.Value, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy chi nhánh với mã: {effectiveBranchId.Value}");

        if (requireActiveBranch && (!branch.IsActive || !branch.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase)))
            throw new ValidationException($"Chi nhánh {branch.Name} hiện đang tạm ngưng hoạt động.");
    }

    return (operatorUser, branch);
}

    private static DateTime ToVietnamDateOrDate(DateTime dt) =>
        dt.TimeOfDay == TimeSpan.Zero ? dt.Date : SchedulingHelpers.ToVietnamDate(dt);

    private static CheckinDto MapToDto(Checkin c) => MapToDto(c, includeSensitive: true);

    private static CheckinDto MapToDto(Checkin c, bool includeSensitive)
    {
        int? durationMins = c.CheckOutAt.HasValue
            ? (int)Math.Max(1, Math.Round((SchedulingHelpers.Utc(c.CheckOutAt.Value) - SchedulingHelpers.Utc(c.CheckInAt)).TotalMinutes))
            : null;

        var activeCardCode = includeSensitive
            ? c.Card?.CardCode
                ?? c.Member?.MemberCards?.FirstOrDefault(mc => mc.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))?.CardCode
                ?? c.Member?.MemberCards?.FirstOrDefault()?.CardCode
            : null;

        return new CheckinDto
        {
            Id = c.Id,
            MemberId = includeSensitive ? c.MemberId : Guid.Empty,
            UserId = includeSensitive ? (c.Member?.UserId ?? Guid.Empty) : Guid.Empty,
            MemberName = includeSensitive ? (c.Member?.User?.FullName ?? string.Empty) : "Hội viên",
            MemberEmail = includeSensitive ? (c.Member?.User?.Email ?? string.Empty) : string.Empty,
            MemberPhone = includeSensitive ? c.Member?.User?.Phone : null,
            CardCode = activeCardCode,
            BranchId = c.BranchId,
            BranchName = c.Branch?.Name ?? string.Empty,
            CardId = includeSensitive ? c.CardId : null,
            BookingId = c.BookingId,
            AttendedClassName = c.Booking?.ClassSession?.GymClass?.Name,
            RecordedBy = includeSensitive ? c.RecordedBy : null,
            RecordedByName = includeSensitive ? c.Recorder?.User?.FullName : null,
            Method = c.Method.ToString(),
            Note = includeSensitive ? c.Note : null,
            CheckInAt = SchedulingHelpers.Utc(c.CheckInAt),
            CheckOutAt = SchedulingHelpers.Utc(c.CheckOutAt),
            IsAutoCheckout = c.IsAutoCheckout,
            DurationMinutes = durationMins
        };
    }
}
