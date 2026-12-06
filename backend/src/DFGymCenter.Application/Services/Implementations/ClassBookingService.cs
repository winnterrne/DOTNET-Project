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

public class ClassBookingService : IClassBookingService
{
    private readonly IClassSessionRepository _classSessionRepository;
    private readonly IWaitlistEntryRepository _waitlistEntryRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly IMemberRepository _memberRepository;
    private readonly IMembershipRepository _membershipRepository;
    private readonly IReviewRepository _reviewRepository;
    private readonly INotificationRepository _notificationRepository;
    private readonly IPTBookingService _ptBookingService;
    private readonly ISystemSettingService _settingService;
    private readonly IRealtimeNotifier _realtimeNotifier;
    private readonly BusinessRuleOptions _ruleOptions;
    private readonly IUnitOfWork _unitOfWork;

    public ClassBookingService(
        IClassSessionRepository classSessionRepository,
        IWaitlistEntryRepository waitlistEntryRepository,
        IBookingRepository bookingRepository,
        IMemberRepository memberRepository,
        IMembershipRepository membershipRepository,
        IReviewRepository reviewRepository,
        INotificationRepository notificationRepository,
        IPTBookingService ptBookingService,
        ISystemSettingService settingService,
        IRealtimeNotifier realtimeNotifier,
        BusinessRuleOptions ruleOptions,
        IUnitOfWork unitOfWork)
    {
        _classSessionRepository = classSessionRepository;
        _waitlistEntryRepository = waitlistEntryRepository;
        _bookingRepository = bookingRepository;
        _memberRepository = memberRepository;
        _membershipRepository = membershipRepository;
        _reviewRepository = reviewRepository;
        _notificationRepository = notificationRepository;
        _ptBookingService = ptBookingService;
        _settingService = settingService;
        _realtimeNotifier = realtimeNotifier;
        _ruleOptions = ruleOptions;
        _unitOfWork = unitOfWork;
    }

    private async Task<int> GetWaitlistCutoffHoursAsync(Guid? branchId, CancellationToken ct)
    {
        var fallback = _ruleOptions.WaitlistCutoffHours > 0 ? _ruleOptions.WaitlistCutoffHours : 8;
        var val = await _settingService.GetIntAsync("WAITLIST_CUTOFF_HOURS", fallback, branchId, ct);
        return val > 0 ? val : fallback;
    }

    private async Task<int> GetCancelDeadlineHoursAsync(Guid? branchId, CancellationToken ct)
    {
        var fallback = _ruleOptions.CancelDeadlineHours > 0 ? _ruleOptions.CancelDeadlineHours : 4;
        var val = await _settingService.GetIntAsync("CANCEL_DEADLINE_HOURS", fallback, branchId, ct);
        return val > 0 ? val : fallback;
    }

    private async Task<int> GetMaxWaitlistSizeAsync(Guid? branchId, CancellationToken ct)
    {
        var val = await _settingService.GetIntAsync("MAX_WAITLIST_SIZE", 10, branchId, ct);
        return val > 0 ? val : 0;
    }

    public async Task<RegisterClassResponseDto> RegisterClassSessionAsync(
        Guid classSessionId,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        (RegisterClassResponseDto Response, Guid NotifyUserId, string NotifyTitle, string NotifyContent) outcome =
            await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var nowUtc = DateTime.UtcNow;
                var member = await _memberRepository.GetByUserIdAsync(currentUserId, ct)
                    ?? throw new NotFoundException("Không tìm thấy hồ sơ hội viên cho tài khoản hiện tại.");

                if (member.User.Status == UserStatus.Locked)
                    throw new ValidationException("Tài khoản của bạn đang bị khóa. Không thể đặt lịch lớp học.");

                var session = await _classSessionRepository.GetByIdWithDetailsAsync(classSessionId, ct)
                    ?? throw new NotFoundException($"Không tìm thấy buổi học với mã: {classSessionId}");

                if (session.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) ||
                    session.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ValidationException("Buổi học này đã bị hủy hoặc đã kết thúc.");
                }

                var startAtUtc = SchedulingHelpers.Utc(session.StartAt);
                var endAtUtc = SchedulingHelpers.Utc(session.EndAt);
                if (startAtUtc <= nowUtc)
                    throw new ValidationException("Buổi học đã bắt đầu hoặc đã qua, không thể đăng ký.");

                var branchId = session.GymClass.BranchId;
                var waitlistCutoffHours = await GetWaitlistCutoffHoursAsync(branchId, ct);
                var cancelDeadlineHours = await GetCancelDeadlineHoursAsync(branchId, ct);
                var maxWaitlistSize = await GetMaxWaitlistSizeAsync(branchId, ct);

                var sessionVnDateTime = startAtUtc.Add(SchedulingHelpers.VietnamOffset);
                var sessionVnDate = sessionVnDateTime.Date;

                var memberships = await _membershipRepository.GetByMemberIdWithPlanAndFreezeAsync(member.Id, ct);
                var (ok, eligibleMembership, errorReason) = SchedulingHelpers.EvaluateMembershipForClass(
                    memberships,
                    branchId,
                    session.GymClass.Branch?.Name ?? string.Empty,
                    sessionVnDate);

                if (!ok || eligibleMembership == null)
                    throw new ValidationException(errorReason ?? "Gói tập không đủ điều kiện đặt lớp.");

                if (await _bookingRepository.HasActiveClassBookingAsync(member.Id, session.Id, ct) ||
                    await _waitlistEntryRepository.GetActiveEntryAsync(session.Id, member.Id, ct) != null)
                {
                    throw new ValidationException("Bạn đã đăng ký hoặc đang trong danh sách chờ của buổi học này.");
                }

                if (await _bookingRepository.HasTimeConflictAsync(member.Id, startAtUtc, endAtUtc, null, ct))
                {
                    throw new ValidationException("Khung giờ buổi học bị trùng với một lịch tập khác đã đặt của bạn.");
                }

                if (eligibleMembership.Plan.MaxBookingsPerMonth > 0)
                {
                    var usedInMonth = await _bookingRepository.CountMonthlyClassBookingsUsedAsync(
                        member.Id, sessionVnDateTime.Year, sessionVnDateTime.Month, eligibleMembership.Id, ct);

                    var myWaitlists = await _waitlistEntryRepository.GetByMemberIdWithDetailsAsync(member.Id, ct);
                    var activeWaitlistInMonth = myWaitlists.Count(w =>
                    {
                        if (!w.Status.Equals("WAITING", StringComparison.OrdinalIgnoreCase) || w.ClassSession == null) return false;
                        var wVn = SchedulingHelpers.Utc(w.ClassSession.StartAt).Add(SchedulingHelpers.VietnamOffset);
                        return wVn.Year == sessionVnDateTime.Year && wVn.Month == sessionVnDateTime.Month;
                    });

                    if (usedInMonth + activeWaitlistInMonth >= eligibleMembership.Plan.MaxBookingsPerMonth)
                    {
                        throw new ValidationException(
                            $"Gói '{eligibleMembership.Plan.Name}' giới hạn tối đa {eligibleMembership.Plan.MaxBookingsPerMonth} lượt đặt lớp/tháng. Bạn đã dùng hết hạn mức tháng {sessionVnDateTime.Month}/{sessionVnDateTime.Year}.");
                    }
                }

                var currentSeats = await _bookingRepository.CountConfirmedSeatsAsync(session.Id, ct);
                var startLocalText = sessionVnDateTime.ToString("HH:mm dd/MM/yyyy");

                if (currentSeats < session.GymClass.Capacity)
                {
                    var booking = new Booking
                    {
                        MemberId = member.Id,
                        MembershipId = eligibleMembership.Id,
                        Type = BookingType.Class,
                        ClassSessionId = session.Id,
                        Status = BookingStatus.Confirmed,
                        CreatedAt = nowUtc
                    };

                    await _bookingRepository.AddAsync(booking, ct);

                    var newSeats = currentSeats + 1;
                    session.Status = newSeats >= session.GymClass.Capacity ? "FULL" : "SCHEDULED";
                    _classSessionRepository.Update(session);

                    const string confirmTitle = "Đặt lớp thành công";
                    var confirmContent = $"Bạn đã đặt chỗ lớp {session.GymClass.Name} lúc {startLocalText} tại {session.GymClass.Room} ({session.GymClass.Branch?.Name}).";
                    await _notificationRepository.AddAsync(
                        SchedulingHelpers.BuildNotification(
                            member.UserId,
                            "BOOKING_CONFIRMED",
                            confirmTitle,
                            confirmContent,
                            "Booking",
                            booking.Id),
                        ct);

                    await _unitOfWork.SaveChangesAsync(ct);

                    var savedBooking = await _bookingRepository.GetByIdWithDetailsAsync(booking.Id, ct) ?? booking;
                    var resp = new RegisterClassResponseDto
                    {
                        Outcome = "CONFIRMED",
                        Message = $"Đặt lớp {session.GymClass.Name} thành công!",
                        Booking = SchedulingHelpers.MapBookingDto(savedBooking, cancelDeadlineHours)
                    };
                    return (resp, member.UserId, confirmTitle, confirmContent);
                }

                var hoursUntilStart = (startAtUtc - nowUtc).TotalHours;
                if (hoursUntilStart <= waitlistCutoffHours)
                {
                    throw new ValidationException(
                        $"Lớp đã đầy và chỉ còn dưới {waitlistCutoffHours} giờ trước giờ học nên danh sách chờ đã đóng. Vui lòng chọn buổi học khác.");
                }

                var currentQueue = await _waitlistEntryRepository.GetWaitingBySessionOrderedAsync(session.Id, ct);
                if (maxWaitlistSize > 0 && currentQueue.Count >= maxWaitlistSize)
                {
                    throw new ValidationException(
                        $"Danh sách chờ của buổi học đã đạt giới hạn tối đa ({maxWaitlistSize} người). Vui lòng chọn buổi học khác.");
                }

                var waitlistEntry = new WaitlistEntry
                {
                    ClassSessionId = session.Id,
                    MemberId = member.Id,
                    PriorityLevel = eligibleMembership.Plan.PriorityLevel,
                    RegisteredAt = nowUtc,
                    Status = "WAITING"
                };

                await _waitlistEntryRepository.AddAsync(waitlistEntry, ct);

                session.Status = "FULL";
                _classSessionRepository.Update(session);

                await _unitOfWork.SaveChangesAsync(ct);

                var orderedQueue = await _waitlistEntryRepository.GetWaitingBySessionOrderedAsync(session.Id, ct);
                var position = orderedQueue
                    .Select((entry, index) => new { entry.Id, Position = index + 1 })
                    .FirstOrDefault(x => x.Id == waitlistEntry.Id)?.Position ?? orderedQueue.Count;

                const string waitTitle = "Đã vào danh sách chờ";
                var waitContent = $"Lớp {session.GymClass.Name} ({startLocalText}) đã đầy. Bạn đang ở vị trí #{position} trong danh sách chờ (ưu tiên hạng gói: {eligibleMembership.Plan.PriorityLevel}).";
                await _notificationRepository.AddAsync(
                    SchedulingHelpers.BuildNotification(
                        member.UserId,
                        "WAITLIST_JOINED",
                        waitTitle,
                        waitContent,
                        "WaitlistEntry",
                        waitlistEntry.Id),
                    ct);

                await _unitOfWork.SaveChangesAsync(ct);

                var hydratedEntry = orderedQueue.FirstOrDefault(x => x.Id == waitlistEntry.Id) ?? waitlistEntry;
                hydratedEntry.ClassSession = session;

                var waitResp = new RegisterClassResponseDto
                {
                    Outcome = "WAITLISTED",
                    Message = $"Lớp đã đủ sĩ số. Bạn đã được xếp vào danh sách chờ ở vị trí #{position}.",
                    WaitlistEntry = SchedulingHelpers.MapWaitlistDto(hydratedEntry, position),
                    WaitlistPosition = position
                };
                return (waitResp, member.UserId, waitTitle, waitContent);
            }, IsolationLevel.Serializable, cancellationToken);


        return outcome.Response;
    }

    public async Task<CancelBookingResultDto> CancelClassBookingAsync(
        Guid bookingId,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        (CancelBookingResultDto Result, List<(Guid UserId, string Title, string Content)> Notifications) tx =
            await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var nowUtc = DateTime.UtcNow;
                var notifs = new List<(Guid, string, string)>();
                var booking = await _bookingRepository.GetByIdWithDetailsAsync(bookingId, ct)
                    ?? throw new NotFoundException($"Không tìm thấy lịch đặt với mã: {bookingId}");

                if (booking.Member.UserId != currentUserId)
                    throw new UnauthorizedAccessException("Bạn không có quyền hủy lịch đặt của người khác.");

                if (booking.Type != BookingType.Class || booking.ClassSession == null)
                    throw new ValidationException("Chỉ hỗ trợ hủy lịch đặt lớp học nhóm qua chức năng này.");

                if (booking.Status != BookingStatus.Confirmed)
                    throw new ValidationException("Chỉ có thể hủy lịch đặt đang ở trạng thái Đã xác nhận.");

                var session = booking.ClassSession;
                var branchId = session.GymClass.BranchId;
                var cancelDeadlineHours = await GetCancelDeadlineHoursAsync(branchId, ct);
                var waitlistCutoffHours = await GetWaitlistCutoffHoursAsync(branchId, ct);

                var startAtUtc = SchedulingHelpers.Utc(session.StartAt);
                if (startAtUtc <= nowUtc)
                    throw new ValidationException("Buổi học đã bắt đầu hoặc đã kết thúc, không thể hủy.");

                var hoursUntilStart = (startAtUtc - nowUtc).TotalHours;
                var isTimely = hoursUntilStart >= cancelDeadlineHours;

                booking.Status = isTimely ? BookingStatus.Cancelled : BookingStatus.LateCancelled;
                booking.CancelledAt = nowUtc;
                _bookingRepository.Update(booking);

                var startLocalText = startAtUtc.Add(SchedulingHelpers.VietnamOffset).ToString("HH:mm dd/MM/yyyy");
                const string cancelTitle = "Đã hủy lịch lớp học";
                var cancelContent = isTimely
                    ? $"Bạn đã hủy lớp {session.GymClass.Name} ({startLocalText}) đúng hạn và được hoàn lại lượt đặt."
                    : $"Bạn đã hủy lớp {session.GymClass.Name} ({startLocalText}) sát giờ (dưới {cancelDeadlineHours}h), lượt đặt vẫn được tính là đã sử dụng.";

                await _notificationRepository.AddAsync(
                    SchedulingHelpers.BuildNotification(
                        booking.Member.UserId,
                        "BOOKING_CANCELLED",
                        cancelTitle,
                        cancelContent,
                        "Booking",
                        booking.Id),
                    ct);
                notifs.Add((booking.Member.UserId, cancelTitle, cancelContent));

                await _unitOfWork.SaveChangesAsync(ct);

                string? promotedMemberName = null;

                // Quy ước 1-B: Mọi lần hủy đều đôn người đầu hàng chờ nếu còn WAITING trước giờ học
                if (!session.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) &&
                    !session.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase))
                {
                    var promo = await TryPromoteNextFromWaitlistAsync(session, nowUtc, ct);
                    if (promo != null)
                    {
                        promotedMemberName = promo.Value.MemberName;
                        notifs.Add((promo.Value.UserId, promo.Value.Title, promo.Value.Content));
                    }
                }

                var remainingSeats = await _bookingRepository.CountConfirmedSeatsAsync(session.Id, ct);
                if (!session.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) &&
                    !session.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase))
                {
                    session.Status = remainingSeats >= session.GymClass.Capacity ? "FULL" : "SCHEDULED";
                    _classSessionRepository.Update(session);
                    await _unitOfWork.SaveChangesAsync(ct);
                }

                var msg = isTimely
                    ? $"Đã hủy lịch lớp {session.GymClass.Name} và hoàn lại lượt đặt."
                    : $"Đã hủy lịch muộn (dưới {cancelDeadlineHours} giờ). Lượt đặt vẫn tính là đã sử dụng.";

                if (!string.IsNullOrEmpty(promotedMemberName))
                    msg += $" Hệ thống đã tự động xếp hội viên {promotedMemberName} từ danh sách chờ vào lớp.";

                var result = new CancelBookingResultDto
                {
                    BookingId = booking.Id,
                    Status = booking.Status.ToString(),
                    IsTimely = isTimely,
                    QuotaRefunded = isTimely,
                    PromotedWaitlist = !string.IsNullOrEmpty(promotedMemberName),
                    PromotedMemberName = promotedMemberName,
                    Message = msg
                };
                return (result, notifs);
            }, IsolationLevel.Serializable, cancellationToken);



        return tx.Result;
    }

    public async Task CancelWaitlistEntryAsync(
        Guid waitlistEntryId,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var entry = await _waitlistEntryRepository.GetByIdAsync(waitlistEntryId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy đăng ký hàng chờ với mã: {waitlistEntryId}");

        var member = await _memberRepository.GetByUserIdAsync(currentUserId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy hồ sơ hội viên.");

        if (entry.MemberId != member.Id)
            throw new UnauthorizedAccessException("Bạn không có quyền hủy danh sách chờ của hội viên khác.");

        if (!entry.Status.Equals("WAITING", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException("Yêu cầu hàng chờ này không còn ở trạng thái đang chờ.");

        entry.Status = "CANCELLED";
        _waitlistEntryRepository.Update(entry);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> ProcessWaitlistCutoffAsync(CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var globalCutoff = await GetWaitlistCutoffHoursAsync(null, ct);
            var searchLimitUtc = DateTime.UtcNow.AddHours(Math.Max(globalCutoff, 24));

            var candidateSessions = await _classSessionRepository
                .GetSessionsPastWaitlistCutoffWithWaitingEntriesAsync(searchLimitUtc, ct);

            if (candidateSessions.Count == 0)
                return 0;

            var nowUtc = DateTime.UtcNow;
            var expiredCount = 0;

            foreach (var session in candidateSessions)
            {
                var cutoffHours = await GetWaitlistCutoffHoursAsync(session.GymClass.BranchId, ct);
                var startUtc = SchedulingHelpers.Utc(session.StartAt);
                if ((startUtc - nowUtc).TotalHours > cutoffHours)
                    continue;

                var startLocalText = startUtc.Add(SchedulingHelpers.VietnamOffset).ToString("HH:mm dd/MM/yyyy");

                foreach (var entry in session.WaitlistEntries.Where(w => w.Status.Equals("WAITING", StringComparison.OrdinalIgnoreCase)))
                {
                    entry.Status = "EXPIRED";
                    _waitlistEntryRepository.Update(entry);
                    expiredCount++;

                    const string title = "Lớp đã đầy — Đóng danh sách chờ";
                    var content = $"Rất tiếc, lớp {session.GymClass.Name} lúc {startLocalText} vẫn đủ sĩ số trước mốc {cutoffHours} giờ nên hàng chờ tự động đã đóng. Nếu bạn có mặt trực tiếp tại quầy trước giờ học, HLV vẫn có thể hỗ trợ đôn dự bị nếu có học viên vắng.";
                    await _notificationRepository.AddAsync(
                        SchedulingHelpers.BuildNotification(
                            entry.Member.UserId,
                            "WAITLIST_EXPIRED",
                            title,
                            content,
                            "ClassSession",
                            session.Id),
                        ct);
                }
            }

            if (expiredCount > 0)
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }

            return expiredCount;
        }, IsolationLevel.Serializable, cancellationToken);
    }

    public async Task<MyScheduleSummaryDto> GetMyScheduleAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        await ProcessWaitlistCutoffAsync(cancellationToken);

        var cancelDeadlineHours = await GetCancelDeadlineHoursAsync(null, cancellationToken);
        var waitlistCutoffHours = await GetWaitlistCutoffHoursAsync(null, cancellationToken);

        var member = await _memberRepository.GetByUserIdAsync(currentUserId, cancellationToken);
        var todayVn = DateTime.UtcNow.Add(SchedulingHelpers.VietnamOffset).Date;
        if (member == null)
        {
            return new MyScheduleSummaryDto
            {
                CurrentYear = todayVn.Year,
                CurrentMonth = todayVn.Month,
                CancelDeadlineHours = cancelDeadlineHours,
                WaitlistCutoffHours = waitlistCutoffHours
            };
        }

        var memberships = await _membershipRepository.GetByMemberIdWithPlanAndFreezeAsync(member.Id, cancellationToken);
        var gymMemberships = memberships
            .Where(m => m.Plan != null && !SchedulingHelpers.IsPtPlan(m.Plan.PlanType))
            .OrderByDescending(m => m.Plan.PriorityLevel)
            .ThenByDescending(m => m.EndDate)
            .ToList();

        var validGymMemberships = gymMemberships
            .Where(m => m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen)
            .ToList();

        var currentMembership = validGymMemberships.FirstOrDefault(m =>
                m.StartDate.Date <= todayVn && todayVn <= m.EndDate.Date)
            ?? gymMemberships.FirstOrDefault();

        var bookings = await _bookingRepository.GetByMemberIdWithDetailsAsync(member.Id, null, cancellationToken);
        var waitlistEntries = await _waitlistEntryRepository.GetByMemberIdWithDetailsAsync(member.Id, cancellationToken);

        var monthlyQuotas = BuildMonthlyClassQuotas(validGymMemberships, bookings, waitlistEntries, todayVn);
        var currentQuota = monthlyQuotas.FirstOrDefault(q => q.Year == todayVn.Year && q.Month == todayVn.Month);

        var isFrozenToday = currentMembership != null && (
            currentMembership.Status == MembershipStatus.Frozen ||
            currentMembership.FreezeRequests.Any(fr =>
                fr.Status == FreezeRequestStatus.Approved &&
                fr.FromDate.Date <= todayVn &&
                todayVn <= fr.ToDate.Date));

        var membershipStatusLabel = currentMembership == null
            ? null
            : isFrozenToday ? "FROZEN" : currentMembership.Status.ToString().ToUpperInvariant();

        var mappedBookings = bookings
            .Select(b => SchedulingHelpers.MapBookingDto(b, cancelDeadlineHours))
            .OrderByDescending(b => b.StartAt)
            .ToList();

        var mappedWaitlist = waitlistEntries
            .Where(w => !w.Status.Equals("PROMOTED", StringComparison.OrdinalIgnoreCase))
            .Select(w =>
            {
                var pos = 0;
                if (w.Status.Equals("WAITING", StringComparison.OrdinalIgnoreCase) && w.ClassSession?.WaitlistEntries != null)
                {
                    var ordered = w.ClassSession.WaitlistEntries
                        .Where(x => x.Status.Equals("WAITING", StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(x => x.PriorityLevel)
                        .ThenBy(x => x.RegisteredAt)
                        .ToList();
                    var idx = ordered.FindIndex(x => x.Id == w.Id);
                    pos = idx >= 0 ? idx + 1 : 0;
                }
                return SchedulingHelpers.MapWaitlistDto(w, pos);
            })
            .ToList();

        var currentMax = currentQuota?.MaxBookingsPerMonth ?? 0;
        var currentUsed = currentQuota?.UsedBookings ?? 0;
        var currentUnlimited = currentQuota != null && currentQuota.IsUnlimited;
        var currentRemaining = currentQuota == null
            ? 0
            : currentQuota.RemainingBookings;

        return new MyScheduleSummaryDto
        {
            ActiveMembershipId = currentQuota?.MembershipId,
            ActivePlanName = currentMembership?.Plan?.Name,
            MembershipStatus = membershipStatusLabel,
            PriorityLevel = currentMembership?.Plan?.PriorityLevel ?? 0,
            MaxBookingsPerMonth = currentMax,
            UsedBookingsThisMonth = currentUsed,
            RemainingBookingsThisMonth = currentRemaining,
            IsUnlimitedBookingsThisMonth = currentUnlimited,
            CurrentYear = todayVn.Year,
            CurrentMonth = todayVn.Month,
            MonthlyQuotas = monthlyQuotas,
            CancelDeadlineHours = cancelDeadlineHours,
            WaitlistCutoffHours = waitlistCutoffHours,
            Bookings = mappedBookings,
            WaitlistEntries = mappedWaitlist
        };
    }

    private static List<MonthlyClassQuotaDto> BuildMonthlyClassQuotas(
        IReadOnlyList<Membership> validGymMemberships,
        IReadOnlyList<Booking> bookings,
        IReadOnlyList<WaitlistEntry> waitlistEntries,
        DateTime todayVn)
    {
        if (validGymMemberships.Count == 0)
            return new List<MonthlyClassQuotaDto>();

        var currentMonthStart = new DateTime(todayVn.Year, todayVn.Month, 1);
        var minMonth = currentMonthStart;
        var maxMonth = currentMonthStart;

        foreach (var m in validGymMemberships)
        {
            var startMonth = new DateTime(m.StartDate.Year, m.StartDate.Month, 1);
            var endMonth = new DateTime(m.EndDate.Year, m.EndDate.Month, 1);
            if (startMonth < minMonth) minMonth = startMonth;
            if (endMonth > maxMonth) maxMonth = endMonth;
        }

        // Giới hạn tối đa 24 tháng tính từ hiện tại để JSON gọn ngay cả với gói dài hạn đặc biệt
        var maxHorizonMonth = currentMonthStart.AddMonths(24);
        if (maxMonth > maxHorizonMonth) maxMonth = maxHorizonMonth;
        var minHorizonMonth = currentMonthStart.AddMonths(-12);
        if (minMonth < minHorizonMonth) minMonth = minHorizonMonth;

        var result = new List<MonthlyClassQuotaDto>();

        for (var cursor = minMonth; cursor <= maxMonth; cursor = cursor.AddMonths(1))
        {
            var monthStart = cursor;
            var monthEnd = cursor.AddMonths(1).AddDays(-1);
            var isCurrentMonth = cursor.Year == todayVn.Year && cursor.Month == todayVn.Month;

            var coveringMembership = isCurrentMonth
                ? validGymMemberships.FirstOrDefault(m => m.StartDate.Date <= todayVn && todayVn <= m.EndDate.Date)
                  ?? validGymMemberships.FirstOrDefault(m => m.StartDate.Date <= monthEnd && m.EndDate.Date >= monthStart)
                : validGymMemberships.FirstOrDefault(m => m.StartDate.Date <= monthEnd && m.EndDate.Date >= monthStart);

            if (coveringMembership == null)
                continue;

            var usedBookings = bookings.Count(b =>
            {
                if (b.Type != BookingType.Class || b.MembershipId != coveringMembership.Id || b.ClassSession == null)
                    return false;
                if (b.Status != BookingStatus.Confirmed &&
                    b.Status != BookingStatus.Attended &&
                    b.Status != BookingStatus.NoShow &&
                    b.Status != BookingStatus.LateCancelled)
                    return false;
                var bVn = SchedulingHelpers.Utc(b.ClassSession.StartAt).Add(SchedulingHelpers.VietnamOffset);
                return bVn.Year == cursor.Year && bVn.Month == cursor.Month;
            });

            var waitingInMonth = waitlistEntries.Count(w =>
            {
                if (!w.Status.Equals("WAITING", StringComparison.OrdinalIgnoreCase) || w.ClassSession == null)
                    return false;
                var wVn = SchedulingHelpers.Utc(w.ClassSession.StartAt).Add(SchedulingHelpers.VietnamOffset);
                return wVn.Year == cursor.Year && wVn.Month == cursor.Month;
            });

            var maxBookings = Math.Max(0, coveringMembership.Plan?.MaxBookingsPerMonth ?? 0);
            var usedTotal = usedBookings + waitingInMonth;
            var isUnlimited = maxBookings == 0;
            var isFrozen = coveringMembership.Status == MembershipStatus.Frozen ||
                (isCurrentMonth && coveringMembership.FreezeRequests.Any(fr =>
                    fr.Status == FreezeRequestStatus.Approved &&
                    fr.FromDate.Date <= todayVn &&
                    todayVn <= fr.ToDate.Date));

            result.Add(new MonthlyClassQuotaDto
            {
                Year = cursor.Year,
                Month = cursor.Month,
                MembershipId = coveringMembership.Id,
                PlanName = coveringMembership.Plan?.Name,
                MembershipStatus = isFrozen ? "FROZEN" : coveringMembership.Status.ToString().ToUpperInvariant(),
                MaxBookingsPerMonth = maxBookings,
                UsedBookings = usedTotal,
                RemainingBookings = isUnlimited ? null : Math.Max(0, maxBookings - usedTotal),
                IsUnlimited = isUnlimited
            });
        }

        return result;
    }

    public async Task<IReadOnlyList<BookingDto>> GetMyClassBookingsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var cancelDeadlineHours = await GetCancelDeadlineHoursAsync(null, cancellationToken);

        var member = await _memberRepository.GetByUserIdAsync(currentUserId, cancellationToken);
        if (member == null) return Array.Empty<BookingDto>();

        var list = await _bookingRepository.GetByMemberIdWithDetailsAsync(member.Id, BookingType.Class, cancellationToken);
        return list.Select(b => SchedulingHelpers.MapBookingDto(b, cancelDeadlineHours)).ToList();
    }

    public async Task<BookingReviewDto> SubmitBookingReviewAsync(
        Guid bookingId,
        Guid currentUserId,
        CreateBookingReviewRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Rating < 1 || request.Rating > 5)
            throw new ValidationException("Điểm đánh giá phải từ 1 đến 5 sao.");

        var booking = await _bookingRepository.GetByIdWithDetailsAsync(bookingId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy lượt đặt lịch với mã: {bookingId}");

        if (booking.Member.UserId != currentUserId)
            throw new UnauthorizedAccessException("Bạn chỉ có thể đánh giá buổi học của chính mình.");

        if (booking.Status != BookingStatus.Attended)
            throw new ValidationException("Chỉ được đánh giá sau khi đã được xác nhận tham gia buổi tập.");

        if (booking.Review != null)
            throw new ValidationException("Bạn đã đánh giá buổi tập này trước đó.");

        var review = new Review
        {
            MemberId = booking.MemberId,
            BookingId = booking.Id,
            ClassId = booking.ClassSession?.ClassId,
            TrainerId = booking.ClassSession?.TrainerId ?? booking.Availability?.TrainerId,
            Rating = request.Rating,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await _reviewRepository.AddAsync(review, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new BookingReviewDto
        {
            Id = review.Id,
            BookingId = booking.Id,
            Rating = review.Rating,
            Comment = review.Comment,
            CreatedAt = SchedulingHelpers.Utc(review.CreatedAt)
        };
    }

    // ================= DOTNET LEGACY COMPATIBILITY METHODS =================

    public async Task<BookingResultDto> BookClassAsync(
        ClassBookingRequest request,
        Guid currentUserId,
        string callerRole = "MEMBER",
        CancellationToken cancellationToken = default)
    {
        var targetUserId = currentUserId;
        var isPrivileged = callerRole.Equals("ADMIN", StringComparison.OrdinalIgnoreCase)
            || callerRole.Equals("STAFF", StringComparison.OrdinalIgnoreCase)
            || callerRole.Equals("RECEPTIONIST", StringComparison.OrdinalIgnoreCase);

        if (request.MemberId.HasValue && request.MemberId.Value != Guid.Empty)
        {
            var callerMember = await _memberRepository.GetByUserIdAsync(currentUserId, cancellationToken);
            var targetMember = await _memberRepository.GetByIdOrUserIdWithDetailsAsync(request.MemberId.Value, cancellationToken)
                ?? throw new NotFoundException("Không tìm thấy thông tin hội viên.");

            if (!isPrivileged && callerMember?.Id != targetMember.Id && targetMember.UserId != currentUserId)
                throw new UnauthorizedAccessException("Bạn không có quyền đặt lớp thay cho hội viên khác.");

            targetUserId = targetMember.UserId;
        }

        var res = await RegisterClassSessionAsync(request.ClassSessionId, targetUserId, cancellationToken);
        return new BookingResultDto
        {
            BookingId = res.Booking?.Id,
            WaitlistEntryId = res.WaitlistEntry?.Id,
            IsWaitlist = res.Outcome == "WAITLISTED",
            Status = res.Outcome,
            Message = res.Message,
            WaitlistPosition = res.WaitlistPosition,
            Booking = res.Booking
        };
    }

    public async Task<CancelBookingResultDto> CancelBookingAsync(
        Guid bookingId,
        Guid currentUserId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        var booking = await _bookingRepository.GetByIdWithDetailsAsync(bookingId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy lượt đặt chỗ với mã: {bookingId}");

        if (booking.Type == BookingType.PersonalTrainer)
        {
            return await _ptBookingService.CancelPTBookingAsync(bookingId, currentUserId, reason, cancellationToken);
        }

        return await CancelClassBookingAsync(bookingId, currentUserId, cancellationToken);
    }

    public async Task<IReadOnlyList<MyScheduleItemDto>> GetMySchedulesAsync(
        Guid currentUserId,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        var summary = await GetMyScheduleAsync(currentUserId, cancellationToken);
        var items = new List<MyScheduleItemDto>();

        foreach (var b in summary.Bookings)
        {
            if (fromDate.HasValue && b.StartAt < fromDate.Value) continue;
            if (toDate.HasValue && b.EndAt > toDate.Value) continue;

            items.Add(new MyScheduleItemDto
            {
                Id = b.Id,
                BookingId = b.Id,
                Type = b.Type,
                Title = b.Title,
                StartAt = b.StartAt ?? b.CreatedAt,
                EndAt = b.EndAt ?? b.CreatedAt,
                BranchName = b.BranchName ?? string.Empty,
                Room = b.Room ?? string.Empty,
                TrainerName = b.TrainerName ?? string.Empty,
                Status = b.Status,
                CanCancel = b.CanCancel,
                IsRefundable = b.IsCancelTimely
            });
        }

        foreach (var w in summary.WaitlistEntries.Where(x => x.Status.Equals("WAITING", StringComparison.OrdinalIgnoreCase)))
        {
            if (fromDate.HasValue && w.StartAt < fromDate.Value) continue;
            if (toDate.HasValue && w.EndAt > toDate.Value) continue;

            items.Add(new MyScheduleItemDto
            {
                Id = w.Id,
                WaitlistEntryId = w.Id,
                Type = "Waitlist",
                Title = $"[Danh sách chờ #{w.Position}] {w.ClassName}",
                StartAt = w.StartAt,
                EndAt = w.EndAt,
                BranchName = w.BranchName,
                Room = w.Room,
                TrainerName = w.TrainerName,
                Status = "WAITING",
                CanCancel = true,
                IsRefundable = false,
                WaitlistPriority = w.PriorityLevel,
                WaitlistPosition = w.Position
            });
        }

        return items.OrderBy(i => i.StartAt).ToList();
    }

    private async Task<(Guid UserId, string Title, string Content, string MemberName)?> TryPromoteNextFromWaitlistAsync(
        ClassSession session,
        DateTime nowUtc,
        CancellationToken ct)
    {
        var seats = await _bookingRepository.CountConfirmedSeatsAsync(session.Id, ct);
        if (seats >= session.GymClass.Capacity)
            return null;

        var waitingQueue = await _waitlistEntryRepository.GetWaitingBySessionOrderedAsync(session.Id, ct);
        if (waitingQueue.Count == 0)
            return null;

        var startAtUtc = SchedulingHelpers.Utc(session.StartAt);
        var endAtUtc = SchedulingHelpers.Utc(session.EndAt);
        var sessionVnDateTime = startAtUtc.Add(SchedulingHelpers.VietnamOffset);
        var sessionVnDate = sessionVnDateTime.Date;
        var startLocalText = sessionVnDateTime.ToString("HH:mm dd/MM/yyyy");

        foreach (var candidate in waitingQueue)
        {
            if (candidate.Member.User.Status == UserStatus.Locked)
                continue;

            var memberships = await _membershipRepository.GetByMemberIdWithPlanAndFreezeAsync(candidate.MemberId, ct);
            var (ok, eligibleMembership, _) = SchedulingHelpers.EvaluateMembershipForClass(
                memberships,
                session.GymClass.BranchId,
                session.GymClass.Branch?.Name ?? string.Empty,
                sessionVnDate);

            if (!ok || eligibleMembership == null)
                continue;

            if (await _bookingRepository.HasActiveClassBookingAsync(candidate.MemberId, session.Id, ct))
                continue;

            if (await _bookingRepository.HasTimeConflictAsync(candidate.MemberId, startAtUtc, endAtUtc, null, ct))
                continue;

            if (eligibleMembership.Plan.MaxBookingsPerMonth > 0)
            {
                var usedInMonth = await _bookingRepository.CountMonthlyClassBookingsUsedAsync(
                    candidate.MemberId, sessionVnDateTime.Year, sessionVnDateTime.Month, eligibleMembership.Id, ct);
                if (usedInMonth >= eligibleMembership.Plan.MaxBookingsPerMonth)
                    continue;
            }

            candidate.Status = "PROMOTED";
            _waitlistEntryRepository.Update(candidate);

            var promotedBooking = new Booking
            {
                MemberId = candidate.MemberId,
                MembershipId = eligibleMembership.Id,
                Type = BookingType.Class,
                ClassSessionId = session.Id,
                Status = BookingStatus.Confirmed,
                CreatedAt = nowUtc
            };
            await _bookingRepository.AddAsync(promotedBooking, ct);

            const string title = "Bạn đã được xếp vào lớp!";
            var content = $"Có chỗ trống ở lớp {session.GymClass.Name} lúc {startLocalText} ({session.GymClass.Room}). Bạn đã được tự động chuyển từ danh sách chờ vào lớp chính thức.";

            await _notificationRepository.AddAsync(
                SchedulingHelpers.BuildNotification(
                    candidate.Member.UserId,
                    "WAITLIST_PROMOTED",
                    title,
                    content,
                    "Booking",
                    promotedBooking.Id),
                ct);

            await _unitOfWork.SaveChangesAsync(ct);
            return (candidate.Member.UserId, title, content, candidate.Member.User.FullName);
        }

        return null;
    }
}
