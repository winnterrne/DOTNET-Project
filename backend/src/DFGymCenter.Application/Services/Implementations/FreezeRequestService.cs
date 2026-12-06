using System.Data;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.Common.Options;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;

namespace DFGymCenter.Application.Services.Implementations;

public class FreezeRequestService : IFreezeRequestService
{
    private readonly IFreezeRequestRepository _freezeRequestRepository;
    private readonly IMembershipRepository _membershipRepository;
    private readonly IMemberRepository _memberRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly IWaitlistEntryRepository _waitlistEntryRepository;
    private readonly IClassSessionRepository _classSessionRepository;
    private readonly INotificationRepository _notificationRepository;
    private readonly ISystemSettingService _settingService;
    private readonly IRealtimeNotifier _realtimeNotifier;
    private readonly IUnitOfWork _unitOfWork;
    private readonly BusinessRuleOptions _ruleOptions;

    public FreezeRequestService(
        IFreezeRequestRepository freezeRequestRepository,
        IMembershipRepository membershipRepository,
        IMemberRepository memberRepository,
        IStaffRepository staffRepository,
        IBookingRepository bookingRepository,
        IWaitlistEntryRepository waitlistEntryRepository,
        IClassSessionRepository classSessionRepository,
        INotificationRepository notificationRepository,
        ISystemSettingService settingService,
        IRealtimeNotifier realtimeNotifier,
        IUnitOfWork unitOfWork,
        BusinessRuleOptions ruleOptions)
    {
        _freezeRequestRepository = freezeRequestRepository;
        _membershipRepository = membershipRepository;
        _memberRepository = memberRepository;
        _staffRepository = staffRepository;
        _bookingRepository = bookingRepository;
        _waitlistEntryRepository = waitlistEntryRepository;
        _classSessionRepository = classSessionRepository;
        _notificationRepository = notificationRepository;
        _settingService = settingService;
        _realtimeNotifier = realtimeNotifier;
        _unitOfWork = unitOfWork;
        _ruleOptions = ruleOptions;
    }

    public async Task<IReadOnlyList<FreezeRequestDto>> GetMyFreezeRequestsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, cancellationToken);
        if (member == null) return Array.Empty<FreezeRequestDto>();

        var list = await _freezeRequestRepository.GetByMemberIdWithDetailsAsync(member.Id, cancellationToken);
        return list.Select(f => MapFreezeDto(f, member.User.FullName, member.User.Phone, 0)).ToList();
    }

    public async Task<IReadOnlyList<FreezeRequestDto>> GetAllFreezeRequestsAsync(
        Guid operatorUserId,
        string? operatorRole,
        string? status = null,
        Guid? branchId = null,
        CancellationToken cancellationToken = default)
    {
        var isAdmin = string.Equals(operatorRole, "ADMIN", StringComparison.OrdinalIgnoreCase);
        Guid? effectiveBranchId;

        if (isAdmin)
        {
            effectiveBranchId = branchId.HasValue && branchId.Value != Guid.Empty ? branchId : null;
        }
        else
        {
            var staff = await _staffRepository.GetByUserIdWithUserAsync(operatorUserId, cancellationToken);
            if (staff == null || staff.BranchId == Guid.Empty)
                throw new ValidationException("Tài khoản Lễ tân chưa được phân công chi nhánh làm việc.");

            if (branchId.HasValue && branchId.Value != Guid.Empty && branchId.Value != staff.BranchId)
                throw new ValidationException("Lễ tân chỉ được xem yêu cầu tạm ngưng thuộc chi nhánh mình phụ trách.");

            effectiveBranchId = staff.BranchId;
        }

        FreezeRequestStatus? filterStatus = null;
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse<FreezeRequestStatus>(status, true, out var parsedStatus))
                filterStatus = parsedStatus;
        }

        var list = await _freezeRequestRepository.GetAllWithDetailsAsync(filterStatus, effectiveBranchId, cancellationToken);

        var pendingMemberIds = list
            .Where(f => f.Status == FreezeRequestStatus.Pending)
            .Select(f => f.Membership.MemberId)
            .Distinct()
            .ToList();

        var bookingsByMember = new Dictionary<Guid, List<Booking>>();
        var waitlistsByMember = new Dictionary<Guid, List<WaitlistEntry>>();

        if (pendingMemberIds.Count > 0)
        {
            var activeBookings = await _bookingRepository.GetActiveByMemberIdsWithDetailsAsync(
                pendingMemberIds,
                asNoTracking: true,
                cancellationToken);

            bookingsByMember = activeBookings.GroupBy(b => b.MemberId).ToDictionary(g => g.Key, g => g.ToList());

            var activeWaitlists = await _waitlistEntryRepository.GetWaitingByMemberIdsWithSessionAsync(
                pendingMemberIds,
                asNoTracking: true,
                cancellationToken);

            waitlistsByMember = activeWaitlists.GroupBy(w => w.MemberId).ToDictionary(g => g.Key, g => g.ToList());
        }

        var results = new List<FreezeRequestDto>(list.Count);
        foreach (var fr in list)
        {
            int affected = 0;
            if (fr.Status == FreezeRequestStatus.Pending)
            {
                var fromDate = fr.FromDate.Date;
                var toDate = fr.ToDate.Date;
                if (bookingsByMember.TryGetValue(fr.Membership.MemberId, out var mBookings))
                {
                    affected += mBookings.Count(b =>
                    {
                        var dt = b.Type == BookingType.Class ? b.ClassSession?.StartAt : b.Availability?.StartAt;
                        if (dt == null) return false;
                        var vnDate = SchedulingHelpers.ToVietnamDate(dt.Value);
                        return vnDate >= fromDate && vnDate <= toDate;
                    });
                }
                if (waitlistsByMember.TryGetValue(fr.Membership.MemberId, out var mWaitlists))
                {
                    affected += mWaitlists.Count(w =>
                    {
                        if (w.ClassSession == null) return false;
                        var vnDate = SchedulingHelpers.ToVietnamDate(w.ClassSession.StartAt);
                        return vnDate >= fromDate && vnDate <= toDate;
                    });
                }
            }

            results.Add(MapFreezeDto(
                fr,
                fr.Membership.Member?.User?.FullName ?? "Hội viên",
                fr.Membership.Member?.User?.Phone,
                affected));
        }

        return results;
    }

    public async Task<FreezeRequestDto> CreateFreezeRequestAsync(
        Guid userId,
        CreateFreezeRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new ValidationException("Vui lòng nhập lý do tạm ngưng gói.");
        if (request.Days <= 0)
            throw new ValidationException("Số ngày tạm ngưng phải lớn hơn 0.");

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, ct)
                ?? throw new NotFoundException("Không tìm thấy hồ sơ hội viên.");

            var membership = await _membershipRepository.GetByIdAndMemberIdWithDetailsAsync(request.MembershipId, member.Id, ct)
                ?? throw new NotFoundException("Không tìm thấy gói hội viên.");

            if (SchedulingHelpers.IsPtPlan(membership.Plan.PlanType))
                throw new ValidationException("Gói PT 1-kèm-1 không áp dụng chính sách tạm ngưng (Freeze).");

            if (membership.Status != MembershipStatus.Active && membership.Status != MembershipStatus.Frozen)
                throw new ValidationException("Chỉ có thể yêu cầu tạm ngưng cho gói hội viên đang hiệu lực.");

            if (membership.Plan.MaxFreezeTimes <= 0 || membership.Plan.MaxFreezeDays <= 0)
                throw new ValidationException($"Gói '{membership.Plan.Name}' không hỗ trợ tạm ngưng (Freeze).");

            if (membership.FreezeRequests.Any(f => f.Status == FreezeRequestStatus.Pending))
                throw new ValidationException("Gói tập này đang có một yêu cầu tạm ngưng chờ lễ tân duyệt.");

            var approved = membership.FreezeRequests.Where(f => f.Status == FreezeRequestStatus.Approved).ToList();
            var usedTimes = approved.Count;
            var usedDays = approved.Sum(f => f.Days);

            if (usedTimes >= membership.Plan.MaxFreezeTimes)
                throw new ValidationException($"Bạn đã sử dụng hết {membership.Plan.MaxFreezeTimes} lần tạm ngưng cho phép của gói.");

            var remainDays = membership.Plan.MaxFreezeDays - usedDays;
            if (request.Days > remainDays)
                throw new ValidationException($"Số ngày tạm ngưng vượt quá hạn mức còn lại ({remainDays} ngày).");

            var todayVn = SchedulingHelpers.ToVietnamDate(DateTime.UtcNow);
            var fromDate = ParseCalendarDateVn(request.FromDate);
            var membershipStartVn = ToVietnamDateOrDate(membership.StartDate);
            var membershipEndVn = ToVietnamDateOrDate(membership.EndDate);

            if (fromDate <= todayVn)
                throw new ValidationException("Ngày bắt đầu tạm ngưng phải từ ngày mai trở đi.");

            if (fromDate < membershipStartVn)
                throw new ValidationException("Ngày bắt đầu tạm ngưng không thể trước ngày bắt đầu hiệu lực của gói.");

            if (fromDate > membershipEndVn)
                throw new ValidationException("Ngày bắt đầu tạm ngưng không thể sau ngày hết hạn gói.");

            var toDate = fromDate.AddDays(request.Days - 1);

            var overlappingApproved = FindOverlappingApprovedFreeze(membership.FreezeRequests, fromDate, toDate);
            if (overlappingApproved != null)
            {
                throw new ValidationException(
                    $"Khoảng thời gian {fromDate:dd/MM/yyyy} – {toDate:dd/MM/yyyy} bị chồng lấn với kỳ tạm ngưng đã duyệt ({overlappingApproved.FromDate:dd/MM/yyyy} – {overlappingApproved.ToDate:dd/MM/yyyy}).");
            }

            var freeze = new FreezeRequest
            {
                MembershipId = membership.Id,
                FromDate = DateTime.SpecifyKind(fromDate, DateTimeKind.Utc),
                ToDate = DateTime.SpecifyKind(toDate, DateTimeKind.Utc),
                Days = request.Days,
                Reason = request.Reason.Trim(),
                Status = FreezeRequestStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            await _freezeRequestRepository.AddAsync(freeze, ct);

            var staffUserIds = (membership.BranchId.HasValue
                ? await _staffRepository.GetStaffUserIdsByBranchIdAsync(membership.BranchId.Value, ct)
                : (await _staffRepository.GetAllAsync(ct)).Select(s => s.UserId).ToList())
                .Distinct()
                .ToList();

            const string staffTitle = "Có yêu cầu tạm ngưng gói mới";
            var staffContent = $"Hội viên {member.User.FullName} vừa gửi yêu cầu tạm ngưng gói {membership.Plan.Name} ({request.Days} ngày, từ {fromDate:dd/MM/yyyy}).";

            foreach (var staffUid in staffUserIds)
            {
                await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                    staffUid,
                    "FREEZE_REQUESTED",
                    staffTitle,
                    staffContent,
                    "FreezeRequest",
                    freeze.Id), ct);
            }

            await _unitOfWork.SaveChangesAsync(ct);

            freeze.Membership = membership;
            return MapFreezeDto(freeze, member.User.FullName, member.User.Phone, 0);
        }, IsolationLevel.Serializable, cancellationToken);
    }

    public async Task<FreezeRequestDto> HandleFreezeRequestAsync(
        Guid staffUserId,
        string? operatorRole,
        Guid freezeRequestId,
        HandleFreezeRequest request,
        CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var freeze = await _freezeRequestRepository.GetByIdWithFullDetailsAsync(freezeRequestId, ct)
                ?? throw new NotFoundException("Không tìm thấy yêu cầu tạm ngưng.");

            if (freeze.Status != FreezeRequestStatus.Pending)
                throw new ValidationException("Yêu cầu tạm ngưng này đã được xử lý trước đó.");

            var isAdmin = string.Equals(operatorRole, "ADMIN", StringComparison.OrdinalIgnoreCase);
            var staff = await _staffRepository.GetByUserIdWithUserAsync(staffUserId, ct);

            if (!isAdmin)
            {
                if (staff == null || staff.BranchId == Guid.Empty)
                    throw new ValidationException("Tài khoản Lễ tân chưa được phân công chi nhánh làm việc.");

                if (!IsMembershipAccessibleFromBranch(freeze.Membership, staff.BranchId))
                    throw new ValidationException("Lễ tân chỉ được xử lý yêu cầu tạm ngưng thuộc chi nhánh mình phụ trách.");
            }

            var trimmedNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            if (!request.Approve && string.IsNullOrWhiteSpace(trimmedNote))
                throw new ValidationException("Vui lòng nhập lý do khi từ chối yêu cầu tạm ngưng.");

            freeze.HandledBy = staff?.Id;
            freeze.Handler = staff;
            freeze.HandledAt = DateTime.UtcNow;
            freeze.Note = trimmedNote;

            var member = freeze.Membership.Member;
            var memberUserId = member.UserId;
            var noteSuffix = string.IsNullOrWhiteSpace(trimmedNote) ? string.Empty : $" Lý do/Ghi chú: {trimmedNote}";

            if (!request.Approve)
            {
                freeze.Status = FreezeRequestStatus.Rejected;
                const string rejectTitle = "Yêu cầu tạm ngưng gói bị từ chối";
                var rejectContent = $"Yêu cầu tạm ngưng {freeze.Days} ngày ({freeze.FromDate:dd/MM/yyyy} – {freeze.ToDate:dd/MM/yyyy}) cho gói {freeze.Membership.Plan.Name} chưa được duyệt.{noteSuffix}";

                await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                    memberUserId,
                    "FREEZE_REJECTED",
                    rejectTitle,
                    rejectContent,
                    "FreezeRequest",
                    freeze.Id), ct);

                await _unitOfWork.SaveChangesAsync(ct);

                return MapFreezeDto(freeze, member.User.FullName, member.User.Phone, 0);
            }

            if (freeze.Membership.Status != MembershipStatus.Active && freeze.Membership.Status != MembershipStatus.Frozen)
                throw new ValidationException("Gói hội viên không còn ở trạng thái hiệu lực để duyệt tạm ngưng.");

            var todayVn = SchedulingHelpers.ToVietnamDate(DateTime.UtcNow);
            var fromDate = freeze.FromDate.Date;
            var toDate = freeze.ToDate.Date;
            var membershipStartVn = ToVietnamDateOrDate(freeze.Membership.StartDate);
            var membershipEndVn = ToVietnamDateOrDate(freeze.Membership.EndDate);

            if (fromDate < todayVn)
                throw new ValidationException("Ngày bắt đầu tạm ngưng của yêu cầu đã qua, không thể duyệt.");

            if (fromDate < membershipStartVn || fromDate > membershipEndVn)
                throw new ValidationException("Khoảng thời gian tạm ngưng không còn nằm trong thời hạn gói tập.");

            var approvedList = freeze.Membership.FreezeRequests
                .Where(f => f.Status == FreezeRequestStatus.Approved && f.Id != freeze.Id)
                .ToList();

            if (approvedList.Count >= freeze.Membership.Plan.MaxFreezeTimes)
                throw new ValidationException($"Hội viên đã sử dụng hết {freeze.Membership.Plan.MaxFreezeTimes} lần tạm ngưng cho phép của gói.");

            var remainDays = freeze.Membership.Plan.MaxFreezeDays - approvedList.Sum(f => f.Days);
            if (freeze.Days > remainDays)
                throw new ValidationException($"Số ngày tạm ngưng vượt quá hạn mức còn lại ({remainDays} ngày).");

            var overlapApproved = FindOverlappingApprovedFreeze(approvedList, freeze.FromDate, freeze.ToDate, freeze.Id);
            if (overlapApproved != null)
            {
                throw new ValidationException(
                    $"Khoảng thời gian {freeze.FromDate:dd/MM/yyyy} – {freeze.ToDate:dd/MM/yyyy} bị chồng lấn với kỳ tạm ngưng đã duyệt ({overlapApproved.FromDate:dd/MM/yyyy} – {overlapApproved.ToDate:dd/MM/yyyy}).");
            }

            freeze.Status = FreezeRequestStatus.Approved;
            freeze.Membership.EndDate = freeze.Membership.EndDate.AddDays(freeze.Days);

            var trackedMemberships = await _membershipRepository.GetByMemberIdForUpdateAsync(member.Id, ct);
            var shiftedIds = new HashSet<Guid> { freeze.Membership.Id };
            var shiftQueue = new Queue<Guid>();
            shiftQueue.Enqueue(freeze.Membership.Id);
            while (shiftQueue.Count > 0)
            {
                var parentId = shiftQueue.Dequeue();
                foreach (var renewedChild in trackedMemberships.Where(m =>
                    m.RenewedFromId == parentId &&
                    (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Pending) &&
                    shiftedIds.Add(m.Id)))
                {
                    renewedChild.StartDate = renewedChild.StartDate.AddDays(freeze.Days);
                    renewedChild.EndDate = renewedChild.EndDate.AddDays(freeze.Days);
                    shiftQueue.Enqueue(renewedChild.Id);
                }
            }

            if (fromDate <= todayVn && todayVn <= toDate)
            {
                freeze.Membership.Status = MembershipStatus.Frozen;
            }

            var memberBookings = await _bookingRepository.GetActiveByMemberIdsWithDetailsAsync(
                new[] { member.Id },
                asNoTracking: false,
                ct);

            var affectedClassSessionIds = new HashSet<Guid>();
            var autoCancelledCount = 0;

            foreach (var booking in memberBookings)
            {
                var startAt = booking.Type == BookingType.Class
                    ? booking.ClassSession?.StartAt
                    : booking.Availability?.StartAt;

                if (startAt == null) continue;
                var vnDate = SchedulingHelpers.ToVietnamDate(startAt.Value);
                if (vnDate < fromDate || vnDate > toDate) continue;

                booking.Status = BookingStatus.AutoCancelled;
                booking.CancelledAt = DateTime.UtcNow;
                autoCancelledCount++;

                if (booking.Type == BookingType.PersonalTrainer)
                {
                    if (booking.Availability != null)
                        booking.Availability.IsBooked = false;
                    if (booking.Membership != null)
                        booking.Membership.RemainingSessions += 1;

                    var trainerUserId = booking.Availability?.Trainer?.UserId;
                    if (trainerUserId.HasValue && trainerUserId.Value != Guid.Empty)
                    {
                        var ptStartLocal = SchedulingHelpers.Utc(startAt.Value).Add(SchedulingHelpers.VietnamOffset);
                        await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                            trainerUserId.Value,
                            "PT_CANCELLED",
                            "Lịch PT tự hủy do hội viên bảo lưu gói",
                            $"Hội viên {member.User.FullName} được duyệt tạm ngưng gói ({fromDate:dd/MM/yyyy} – {toDate:dd/MM/yyyy}). Buổi PT lúc {ptStartLocal:HH:mm dd/MM/yyyy} đã tự hủy và mở lại lịch rảnh.",
                            "Booking",
                            booking.Id), ct);
                    }
                }
                else if (booking.ClassSessionId.HasValue)
                {
                    affectedClassSessionIds.Add(booking.ClassSessionId.Value);
                }
            }

            var memberWaitlists = await _waitlistEntryRepository.GetWaitingByMemberIdsWithSessionAsync(
                new[] { member.Id },
                asNoTracking: false,
                ct);

            foreach (var w in memberWaitlists)
            {
                if (w.ClassSession == null) continue;
                var vnDate = SchedulingHelpers.ToVietnamDate(w.ClassSession.StartAt);
                if (vnDate >= fromDate && vnDate <= toDate)
                {
                    w.Status = "CANCELLED";
                    autoCancelledCount++;
                }
            }

            await _unitOfWork.SaveChangesAsync(ct);

            if (affectedClassSessionIds.Count > 0)
            {
                await PromoteWaitlistsAfterFreezeAsync(affectedClassSessionIds, ct);
            }

            var extraMsg = autoCancelledCount > 0
                ? $" {autoCancelledCount} lịch tập trong thời gian tạm ngưng đã được tự động hủy và hoàn lượt."
                : string.Empty;

            const string approvedTitle = "Đã duyệt tạm ngưng gói tập";
            var approvedContent = $"Yêu cầu tạm ngưng {freeze.Days} ngày ({freeze.FromDate:dd/MM/yyyy} – {freeze.ToDate:dd/MM/yyyy}) cho gói {freeze.Membership.Plan.Name} đã được duyệt. Hạn mới: {freeze.Membership.EndDate:dd/MM/yyyy}.{extraMsg}{noteSuffix}";

            await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                memberUserId,
                "FREEZE_APPROVED",
                approvedTitle,
                approvedContent,
                "FreezeRequest",
                freeze.Id), ct);

            await _unitOfWork.SaveChangesAsync(ct);

            return MapFreezeDto(freeze, member.User.FullName, member.User.Phone, autoCancelledCount);
        }, IsolationLevel.Serializable, cancellationToken);
    }

    private async Task PromoteWaitlistsAfterFreezeAsync(
        IEnumerable<Guid> sessionIds,
        CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;
        var defaultCutoff = _ruleOptions.WaitlistCutoffHours > 0 ? _ruleOptions.WaitlistCutoffHours : 8;
        var promotedUsers = new List<(Guid UserId, string Title, string Content)>();

        foreach (var sessionId in sessionIds)
        {
            var session = await _classSessionRepository.GetByIdWithDetailsAsync(sessionId, cancellationToken);
            if (session == null ||
                session.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) ||
                session.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase))
                continue;

            var cutoffHours = await _settingService.GetIntAsync(
                "WAITLIST_CUTOFF_HOURS",
                defaultCutoff,
                session.GymClass.BranchId,
                cancellationToken);

            var startUtc = SchedulingHelpers.Utc(session.StartAt);
            var endUtc = SchedulingHelpers.Utc(session.EndAt);
            if ((startUtc - nowUtc).TotalHours > cutoffHours)
            {
                var confirmedSeats = await _bookingRepository.CountConfirmedSeatsAsync(sessionId, cancellationToken);
                if (confirmedSeats < session.GymClass.Capacity)
                {
                    var waitingList = await _waitlistEntryRepository.GetWaitingBySessionOrderedAsync(sessionId, cancellationToken);
                    var sessionVnDateTime = startUtc.Add(SchedulingHelpers.VietnamOffset);
                    var sessionVnDate = sessionVnDateTime.Date;
                    var startLocal = sessionVnDateTime.ToString("HH:mm dd/MM/yyyy");

                    foreach (var candidate in waitingList)
                    {
                        if (candidate.Member.User.Status == UserStatus.Locked)
                            continue;

                        var candidateMemberships = await _membershipRepository.GetByMemberIdWithPlanAndFreezeAsync(
                            candidate.MemberId,
                            cancellationToken);

                        var (ok, eligibleMs, _) = SchedulingHelpers.EvaluateMembershipForClass(
                            candidateMemberships,
                            session.GymClass.BranchId,
                            session.GymClass.Branch?.Name ?? string.Empty,
                            sessionVnDate);

                        if (!ok || eligibleMs == null)
                            continue;

                        if (await _bookingRepository.HasActiveClassBookingAsync(candidate.MemberId, session.Id, cancellationToken))
                            continue;

                        if (await _bookingRepository.HasTimeConflictAsync(candidate.MemberId, startUtc, endUtc, null, cancellationToken))
                            continue;

                        if (eligibleMs.Plan.MaxBookingsPerMonth > 0)
                        {
                            var usedInMonth = await _bookingRepository.CountMonthlyClassBookingsUsedAsync(
                                candidate.MemberId, sessionVnDateTime.Year, sessionVnDateTime.Month, eligibleMs.Id, cancellationToken);
                            if (usedInMonth >= eligibleMs.Plan.MaxBookingsPerMonth)
                                continue;
                        }

                        candidate.Status = "PROMOTED";
                        var promotedBooking = new Booking
                        {
                            MemberId = candidate.MemberId,
                            MembershipId = eligibleMs.Id,
                            Type = BookingType.Class,
                            ClassSessionId = session.Id,
                            Status = BookingStatus.Confirmed,
                            CreatedAt = nowUtc
                        };
                        await _bookingRepository.AddAsync(promotedBooking, cancellationToken);

                        const string promoTitle = "Bạn đã được xếp vào lớp!";
                        var promoContent = $"Có chỗ trống ở lớp {session.GymClass.Name} lúc {startLocal}. Bạn đã được tự động chuyển từ danh sách chờ vào lớp chính thức.";

                        await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                            candidate.Member.UserId,
                            "WAITLIST_PROMOTED",
                            promoTitle,
                            promoContent,
                            "Booking",
                            promotedBooking.Id), cancellationToken);

                        promotedUsers.Add((candidate.Member.UserId, promoTitle, promoContent));
                        break;
                    }
                }
            }

            var updatedSeats = await _bookingRepository.CountConfirmedSeatsAsync(sessionId, cancellationToken);
            session.Status = updatedSeats >= session.GymClass.Capacity ? "FULL" : "SCHEDULED";
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

    }

    private static DateTime ParseCalendarDateVn(DateTime input) =>
        input.Kind == DateTimeKind.Utc && input.TimeOfDay != TimeSpan.Zero
            ? SchedulingHelpers.ToVietnamDate(input)
            : input.Kind == DateTimeKind.Local
                ? SchedulingHelpers.ToVietnamDate(input.ToUniversalTime())
                : input.Date;

    private static DateTime ToVietnamDateOrDate(DateTime dt) =>
        dt.TimeOfDay == TimeSpan.Zero ? dt.Date : SchedulingHelpers.ToVietnamDate(dt);

    private static bool IsMembershipAccessibleFromBranch(Membership ms, Guid branchId)
    {
        if (ms.BranchId.HasValue)
            return ms.BranchId.Value == branchId;

        return ms.Plan.IsAllBranches || ms.Plan.PlanBranches.Any(pb => pb.BranchId == branchId);
    }

    private static FreezeRequest? FindOverlappingApprovedFreeze(
        IEnumerable<FreezeRequest> freezeRequests,
        DateTime fromDate,
        DateTime toDate,
        Guid? excludeId = null)
    {
        return freezeRequests.FirstOrDefault(f =>
            f.Status == FreezeRequestStatus.Approved &&
            (!excludeId.HasValue || f.Id != excludeId.Value) &&
            f.FromDate.Date <= toDate.Date &&
            f.ToDate.Date >= fromDate.Date);
    }

    private static FreezeRequestDto MapFreezeDto(
        FreezeRequest f,
        string memberName,
        string? memberPhone,
        int affectedBookingsCount)
    {
        var approved = f.Membership?.FreezeRequests?
            .Where(x => x.Status == FreezeRequestStatus.Approved)
            .ToList() ?? new List<FreezeRequest>();

        return new FreezeRequestDto
        {
            Id = f.Id,
            MembershipId = f.MembershipId,
            MemberId = f.Membership?.MemberId ?? Guid.Empty,
            MemberName = memberName,
            MemberPhone = memberPhone,
            PlanId = f.Membership?.PlanId ?? Guid.Empty,
            PlanName = f.Membership?.Plan?.Name ?? string.Empty,
            BranchId = f.Membership?.BranchId,
            BranchName = f.Membership?.Branch?.Name,
            PlanEndDate = f.Membership != null ? SchedulingHelpers.Utc(f.Membership.EndDate) : DateTime.UtcNow,
            MaxFreezeTimes = f.Membership?.Plan?.MaxFreezeTimes ?? 0,
            MaxFreezeDays = f.Membership?.Plan?.MaxFreezeDays ?? 0,
            FreezeCountUsed = approved.Count,
            FreezeDaysUsed = approved.Sum(x => x.Days),
            AffectedBookingsCount = affectedBookingsCount,
            FromDate = SchedulingHelpers.Utc(f.FromDate),
            ToDate = SchedulingHelpers.Utc(f.ToDate),
            Days = f.Days,
            Reason = f.Reason,
            Status = f.Status.ToString(),
            HandledBy = f.HandledBy,
            HandledByName = f.Handler?.User?.FullName ?? (f.HandledAt.HasValue && !f.HandledBy.HasValue ? "Quản trị viên" : null),
            CreatedAt = SchedulingHelpers.Utc(f.CreatedAt),
            HandledAt = f.HandledAt.HasValue ? SchedulingHelpers.Utc(f.HandledAt.Value) : null,
            Note = f.Note
        };
    }
}
