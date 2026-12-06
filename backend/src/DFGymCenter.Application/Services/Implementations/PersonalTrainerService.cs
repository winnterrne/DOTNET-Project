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

public class PersonalTrainerService : IPersonalTrainerService
{
    private readonly IMemberRepository _memberRepository;
    private readonly ITrainerRepository _trainerRepository;
    private readonly ITrainerAvailabilityRepository _availabilityRepository;
    private readonly IMembershipRepository _membershipRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly ICheckinRepository _checkinRepository;
    private readonly INotificationRepository _notificationRepository;
    private readonly ISystemSettingService _settingService;
    private readonly BusinessRuleOptions _ruleOptions;
    private readonly IUnitOfWork _unitOfWork;

    public PersonalTrainerService(
        IMemberRepository memberRepository,
        ITrainerRepository trainerRepository,
        ITrainerAvailabilityRepository availabilityRepository,
        IMembershipRepository membershipRepository,
        IBookingRepository bookingRepository,
        ICheckinRepository checkinRepository,
        INotificationRepository notificationRepository,
        ISystemSettingService settingService,
        BusinessRuleOptions ruleOptions,
        IUnitOfWork unitOfWork)
    {
        _memberRepository = memberRepository;
        _trainerRepository = trainerRepository;
        _availabilityRepository = availabilityRepository;
        _membershipRepository = membershipRepository;
        _bookingRepository = bookingRepository;
        _checkinRepository = checkinRepository;
        _notificationRepository = notificationRepository;
        _settingService = settingService;
        _ruleOptions = ruleOptions;
        _unitOfWork = unitOfWork;
    }

    private async Task<int> GetCancelDeadlineHoursAsync(Guid? branchId, CancellationToken ct)
    {
        var fallback = _ruleOptions.CancelDeadlineHours > 0 ? _ruleOptions.CancelDeadlineHours : 4;
        var val = await _settingService.GetIntAsync("CANCEL_DEADLINE_HOURS", fallback, branchId, ct);
        return val > 0 ? val : fallback;
    }

    private async Task<int> GetPtConfirmTimeoutHoursAsync(Guid? branchId, CancellationToken ct)
    {
        var fallback = _ruleOptions.PtConfirmTimeoutHours > 0 ? _ruleOptions.PtConfirmTimeoutHours : 4;
        var val = await _settingService.GetIntAsync("PT_CONFIRM_TIMEOUT_HOURS", fallback, branchId, ct);
        return val > 0 ? val : fallback;
    }

    public async Task<PtBalanceDto> GetPtBalanceAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, cancellationToken);
        if (member == null)
            throw new NotFoundException("Không tìm thấy thông tin hội viên.");

        var now = DateTime.UtcNow;
        var activeMemberships = await _membershipRepository.GetActiveByMemberIdWithPlanAsync(member.Id, now, cancellationToken);

        int freeSessions = 0;
        int packageSessions = 0;
        string? activePlanName = null;
        DateTime? expiryDate = null;

        foreach (var ms in activeMemberships)
        {
            if (activePlanName == null && ms.Plan != null)
            {
                activePlanName = ms.Plan.Name;
                expiryDate = ms.EndDate;
            }

            if (SchedulingHelpers.IsPtPlan(ms.Plan?.PlanType))
            {
                packageSessions += ms.RemainingSessions;
            }
            else
            {
                freeSessions += ms.RemainingSessions;
            }
        }

        return new PtBalanceDto
        {
            Total = freeSessions + packageSessions,
            FreeSessions = freeSessions,
            PackageSessions = packageSessions,
            ActivePlanName = activePlanName ?? "Chưa có gói hiệu lực",
            ExpiryDate = expiryDate.HasValue ? SchedulingHelpers.Utc(expiryDate.Value) : null
        };
    }

    public async Task<PtBookingDto> BookPtSessionAsync(Guid userId, BookPtRequest request, CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, ct)
                    ?? throw new NotFoundException("Không tìm thấy thông tin hội viên.");

                if (member.User.Status == UserStatus.Locked)
                    throw new ValidationException("Tài khoản của bạn đang bị khóa. Không thể đặt lịch PT.");

                var availability = await _availabilityRepository.GetByIdWithTrainerDetailsAsync(request.AvailabilityId, ct)
                    ?? throw new NotFoundException("Khung giờ rảnh không tồn tại.");

                if (availability.IsDeleted)
                    throw new NotFoundException("Khung giờ rảnh không tồn tại.");

                if (availability.IsBooked)
                    throw new ValidationException("Khung giờ này đã được học viên khác đặt.");

                var startAtUtc = SchedulingHelpers.Utc(availability.StartAt);
                var endAtUtc = SchedulingHelpers.Utc(availability.EndAt);
                if (startAtUtc <= DateTime.UtcNow)
                    throw new ValidationException("Không thể đặt khung giờ đã trôi qua.");

                var timeoutHours = await GetPtConfirmTimeoutHoursAsync(availability.Trainer?.BranchId, ct);
                if (startAtUtc <= DateTime.UtcNow.AddHours(timeoutHours))
                    throw new ValidationException($"Khung giờ này chỉ còn dưới {timeoutHours} giờ trước khi bắt đầu, không đủ thời gian để HLV xác nhận.");

                var sessionVnDate = SchedulingHelpers.ToVietnamDate(startAtUtc);
                var allMemberships = await _membershipRepository.GetByMemberIdWithPlanAndFreezeAsync(member.Id, ct);
                var hasValidNonFrozenGym = allMemberships.Any(m =>
                    m.Plan != null &&
                    m.Plan.PlanType.Equals("MEMBERSHIP", StringComparison.OrdinalIgnoreCase) &&
                    (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
                    m.StartDate.Date <= sessionVnDate &&
                    sessionVnDate <= m.EndDate.Date &&
                    !m.FreezeRequests.Any(fr =>
                        fr.Status == FreezeRequestStatus.Approved &&
                        fr.FromDate.Date <= sessionVnDate &&
                        sessionVnDate <= fr.ToDate.Date));

                if (!hasValidNonFrozenGym)
                {
                    throw new ValidationException(
                        $"Gói hội viên của bạn không còn hiệu lực hoặc đang tạm ngưng (Freeze) vào ngày {sessionVnDate:dd/MM/yyyy}.");
                }

                // Tìm gói hội viên còn buổi PT vào ngày diễn ra buổi tập (cho phép gói Frozen nếu ngày hẹn sau khi hết Freeze)
                var eligiblePtMemberships = allMemberships
                    .Where(m =>
                        m.RemainingSessions > 0 &&
                        (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
                        m.StartDate.Date <= sessionVnDate &&
                        sessionVnDate <= m.EndDate.Date &&
                        !m.FreezeRequests.Any(fr =>
                            fr.Status == FreezeRequestStatus.Approved &&
                            fr.FromDate.Date <= sessionVnDate &&
                            sessionVnDate <= fr.ToDate.Date));

                if (request.MembershipId.HasValue && request.MembershipId.Value != Guid.Empty)
                    eligiblePtMemberships = eligiblePtMemberships.Where(m => m.Id == request.MembershipId.Value);

                var membership = eligiblePtMemberships
                    .OrderBy(m => SchedulingHelpers.IsPtPlan(m.Plan?.PlanType) ? 1 : 0)
                    .ThenBy(m => m.EndDate)
                    .FirstOrDefault();

                if (membership == null)
                    throw new ValidationException("Bạn không còn buổi tập PT nào khả dụng cho ngày hẹn này. Vui lòng mua thêm gói PT hoặc gia hạn gói VIP.");

                var trackedMembership = await _membershipRepository.GetByIdAndMemberIdWithDetailsAsync(membership.Id, member.Id, ct)
                    ?? throw new ValidationException("Không tìm thấy gói hội viên hợp lệ.");
                if (trackedMembership.RemainingSessions <= 0)
                    throw new ValidationException("Bạn không còn buổi tập PT nào khả dụng cho ngày hẹn này. Vui lòng mua thêm gói PT hoặc gia hạn gói VIP.");

                var hasConflict = await _bookingRepository.HasTimeConflictAsync(
                    member.Id,
                    startAtUtc,
                    endAtUtc,
                    excludeBookingId: null,
                    ct);

                if (hasConflict)
                    throw new ValidationException("Bạn đã có một lịch tập (lớp nhóm hoặc PT) khác trùng vào khung giờ này.");

                trackedMembership.RemainingSessions -= 1;
                availability.IsBooked = true;

                var cleanNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
                var booking = new Booking
                {
                    MemberId = member.Id,
                    MembershipId = trackedMembership.Id,
                    Type = BookingType.PersonalTrainer,
                    AvailabilityId = availability.Id,
                    Status = BookingStatus.Pending,
                    Note = cleanNote,
                    CreatedAt = DateTime.UtcNow
                };

                await _bookingRepository.AddAsync(booking, ct);

                var startLocalText = startAtUtc.Add(SchedulingHelpers.VietnamOffset).ToString("HH:mm dd/MM/yyyy");
                const string reqTitle = "Có yêu cầu đặt lịch PT mới";
                var reqContent = $"Hội viên {member.User.FullName} đã gửi yêu cầu tập PT 1-kèm-1 vào lúc {startLocalText}.";
                await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                    availability.Trainer!.UserId,
                    "PT_REQUESTED",
                    reqTitle,
                    reqContent,
                    "Booking",
                    booking.Id), ct);

                await _unitOfWork.SaveChangesAsync(ct);

                return new PtBookingDto
                {
                    Id = booking.Id,
                    MemberId = member.Id,
                    MemberName = member.User.FullName,
                    MemberPhone = member.User.Phone,
                    TrainerId = availability.Trainer.Id,
                    TrainerName = availability.Trainer.User.FullName,
                    TrainerSpecialty = availability.Trainer.Specialty,
                    BranchId = availability.Trainer.BranchId,
                    BranchName = availability.Trainer.Branch?.Name ?? "Chi nhánh DFGymCenter",
                    AvailabilityId = availability.Id,
                    StartAt = startAtUtc,
                    EndAt = endAtUtc,
                    Status = booking.Status.ToString().ToUpper(),
                    Note = booking.Note,
                    SourceType = SchedulingHelpers.IsPtPlan(trackedMembership.Plan?.PlanType) ? "pt_package" : "membership_free",
                    CheckedIn = false,
                    CanCancel = true,
                    CanReview = false,
                    IsReviewed = false,
                    CreatedAt = SchedulingHelpers.Utc(booking.CreatedAt)
                };
            }, IsolationLevel.Serializable, cancellationToken);
    }

    public async Task<IEnumerable<PtBookingDto>> GetMyPtBookingsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, cancellationToken);
        if (member == null)
            return Enumerable.Empty<PtBookingDto>();

        var bookings = await _bookingRepository.GetPtBookingsByMemberIdAsync(member.Id, cancellationToken);
        var now = DateTime.UtcNow;

        return bookings.Select(b =>
        {
            var av = b.Availability!;
            var isAttended = b.Status == BookingStatus.Attended;
            var hasCheckedIn = b.Checkin != null || isAttended;
            return new PtBookingDto
            {
                Id = b.Id,
                MemberId = member.Id,
                MemberName = b.Member?.User?.FullName ?? "Hội viên",
                MemberPhone = b.Member?.User?.Phone,
                TrainerId = av.TrainerId,
                TrainerName = av.Trainer?.User?.FullName ?? "HLV",
                TrainerSpecialty = av.Trainer?.Specialty,
                BranchId = av.Trainer?.BranchId ?? Guid.Empty,
                BranchName = av.Trainer?.Branch?.Name ?? "Chi nhánh DFGymCenter",
                AvailabilityId = av.Id,
                StartAt = SchedulingHelpers.Utc(av.StartAt),
                EndAt = SchedulingHelpers.Utc(av.EndAt),
                Status = b.Status.ToString().ToUpper(),
                Note = b.Note,
                SourceType = SchedulingHelpers.IsPtPlan(b.Membership?.Plan?.PlanType) ? "pt_package" : "membership_free",
                CheckedIn = hasCheckedIn,
                CanCancel = b.Status == BookingStatus.Pending || (b.Status == BookingStatus.Confirmed && SchedulingHelpers.Utc(av.StartAt) > now),
                CanReview = isAttended && b.Review == null,
                IsReviewed = b.Review != null,
                CreatedAt = SchedulingHelpers.Utc(b.CreatedAt)
            };
        });
    }

    public async Task<CancelBookingResultDto> CancelPtBookingAsync(Guid userId, Guid bookingId, string? reason, CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, ct);
            if (member == null)
                throw new NotFoundException("Không tìm thấy thông tin hội viên.");

            var booking = await _bookingRepository.GetByIdAndMemberIdWithPtDetailsAsync(bookingId, member.Id, ct);
            if (booking == null)
                throw new NotFoundException("Không tìm thấy thông tin đặt lịch PT.");

            if (booking.Status != BookingStatus.Pending && booking.Status != BookingStatus.Confirmed)
                throw new ValidationException("Không thể hủy buổi tập này.");

            var now = DateTime.UtcNow;
            var cancelDeadlineHours = await GetCancelDeadlineHoursAsync(booking.Availability?.Trainer?.BranchId, ct);
            var isTimely = true;

            if (booking.Availability != null)
            {
                var startUtc = SchedulingHelpers.Utc(booking.Availability.StartAt);
                if (booking.Status == BookingStatus.Confirmed)
                {
                    if (startUtc <= now)
                        throw new ValidationException("Buổi tập đã bắt đầu hoặc đã kết thúc, không thể hủy.");

                    var hoursLeft = (startUtc - now).TotalHours;
                    isTimely = hoursLeft >= cancelDeadlineHours;
                }
                else if (startUtc <= now)
                {
                    throw new ValidationException("Buổi tập đã bắt đầu hoặc đã kết thúc, không thể hủy.");
                }

                booking.Availability.IsBooked = false;
            }

            booking.Status = isTimely ? BookingStatus.Cancelled : BookingStatus.LateCancelled;
            booking.CancelledAt = now;

            // Chỉ hoàn buổi nếu đang Pending hoặc hủy đúng hạn (>= CancelDeadlineHours)
            var refunded = isTimely && booking.Membership != null;
            if (refunded)
            {
                booking.Membership!.RemainingSessions += 1;
            }

            var startLocalText = booking.Availability != null
                ? SchedulingHelpers.Utc(booking.Availability.StartAt).Add(SchedulingHelpers.VietnamOffset).ToString("HH:mm dd/MM/yyyy")
                : string.Empty;

            const string memberTitle = "Đã hủy lịch hẹn PT";
            var memberContent = isTimely
                ? $"Bạn đã hủy lịch PT lúc {startLocalText} đúng hạn và được hoàn lại 1 buổi tập."
                : $"Bạn đã hủy lịch PT lúc {startLocalText} sát giờ (dưới {cancelDeadlineHours}h), buổi tập không được hoàn lại.";

            await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                member.UserId,
                "PT_BOOKING_CANCELLED",
                memberTitle,
                memberContent,
                "Booking",
                booking.Id), ct);

            if (booking.Availability?.Trainer != null)
            {
                const string trainerTitle = "Hội viên đã hủy lịch hẹn PT";
                var trainerContent = $"Hội viên {member.User.FullName} đã hủy lịch hẹn PT lúc {startLocalText}.{(string.IsNullOrWhiteSpace(reason) ? "" : $" Lý do: {reason.Trim()}")}";
                await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                    booking.Availability.Trainer.UserId,
                    "PT_BOOKING_CANCELLED",
                    trainerTitle,
                    trainerContent,
                    "Booking",
                    booking.Id), ct);
            }

            await _unitOfWork.SaveChangesAsync(ct);

            return new CancelBookingResultDto
            {
                BookingId = booking.Id,
                Status = booking.Status.ToString().ToUpperInvariant(),
                IsRefunded = refunded,
                Message = isTimely
                    ? "Đã hủy lịch hẹn PT và hoàn lại 1 buổi tập."
                    : $"Đã hủy lịch hẹn PT sát giờ (dưới {cancelDeadlineHours}h), buổi tập không được hoàn lại."
            };
        }, IsolationLevel.Serializable, cancellationToken);
    }

    public async Task<IEnumerable<TrainerPtRequestItemDto>> GetTrainerPtRequestsAsync(Guid trainerUserId, CancellationToken cancellationToken = default)
    {
        var trainer = await _trainerRepository.GetByUserIdWithDetailsAsync(
            trainerUserId,
            includeAvailabilities: false,
            asNoTracking: true,
            cancellationToken);

        if (trainer == null)
            throw new NotFoundException("Không tìm thấy hồ sơ HLV.");

        var bookings = (await _bookingRepository.GetPtBookingsByTrainerIdAsync(trainer.Id, cancellationToken: cancellationToken)).ToList();

        // Đối soát thêm check-in tại chi nhánh trong ngày diễn ra buổi tập cho các lịch Confirmed
        var confirmedDates = bookings
            .Where(b => b.Status == BookingStatus.Confirmed && b.Checkin == null && b.Availability != null)
            .GroupBy(b => SchedulingHelpers.ToVietnamDate(b.Availability!.StartAt))
            .ToList();

        var checkedInByDate = new Dictionary<DateTime, HashSet<Guid>>();
        foreach (var group in confirmedDates)
        {
            var dayFromUtc = group.Key.Subtract(SchedulingHelpers.VietnamOffset);
            var dayToUtc = group.Key.AddDays(1).Subtract(SchedulingHelpers.VietnamOffset);
            var times = await _checkinRepository.GetCheckedInMemberTimesOnDateAsync(
                trainer.BranchId,
                dayFromUtc,
                dayToUtc,
                group.Select(b => b.MemberId),
                cancellationToken);
            checkedInByDate[group.Key] = times.Keys.ToHashSet();
        }

        return bookings.Select(b =>
        {
            var av = b.Availability!;
            var vnDate = SchedulingHelpers.ToVietnamDate(av.StartAt);
            var hasCheckedIn = b.Checkin != null
                || b.Status == BookingStatus.Attended
                || (checkedInByDate.TryGetValue(vnDate, out var set) && set.Contains(b.MemberId));

            return new TrainerPtRequestItemDto
            {
                Id = b.Id,
                MemberId = b.MemberId,
                MemberName = b.Member?.User?.FullName ?? "Hội viên",
                MemberPhone = b.Member?.User?.Phone,
                BranchId = trainer.BranchId,
                BranchName = trainer.Branch?.Name ?? "Chi nhánh DFGymCenter",
                StartAt = SchedulingHelpers.Utc(av.StartAt),
                EndAt = SchedulingHelpers.Utc(av.EndAt),
                Status = b.Status.ToString().ToUpper(),
                Note = b.Note,
                SourceType = SchedulingHelpers.IsPtPlan(b.Membership?.Plan?.PlanType) ? "pt_package" : "membership_free",
                CheckedIn = hasCheckedIn,
                CreatedAt = SchedulingHelpers.Utc(b.CreatedAt)
            };
        });
    }

    public async Task RespondPtRequestAsync(Guid trainerUserId, Guid bookingId, bool accept, string? reason, CancellationToken cancellationToken = default)
    {
        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var trainer = await _trainerRepository.GetByUserIdAsync(trainerUserId, ct);
            if (trainer == null)
                throw new NotFoundException("Không tìm thấy hồ sơ HLV.");

            var booking = await _bookingRepository.GetByIdAndTrainerIdWithPtDetailsAsync(bookingId, trainer.Id, ct);
            if (booking == null)
                throw new NotFoundException("Không tìm thấy yêu cầu đặt lịch PT.");

            if (booking.Status != BookingStatus.Pending)
                throw new ValidationException("Yêu cầu này không ở trạng thái chờ duyệt.");

            if (accept && booking.Availability != null && SchedulingHelpers.Utc(booking.Availability.StartAt) <= DateTime.UtcNow)
                throw new ValidationException("Khung giờ của yêu cầu này đã qua, không thể xác nhận.");

            var startLocalText = booking.Availability != null
                ? SchedulingHelpers.Utc(booking.Availability.StartAt).Add(SchedulingHelpers.VietnamOffset).ToString("HH:mm dd/MM/yyyy")
                : string.Empty;

            if (accept)
            {
                booking.Status = BookingStatus.Confirmed;
                const string notifyTitle = "Lịch hẹn PT đã được xác nhận";
                var notifyContent = $"HLV {booking.Availability?.Trainer?.User?.FullName ?? "PT"} đã xác nhận lịch tập 1-kèm-1 vào lúc {startLocalText}.";
                await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                    booking.Member.UserId,
                    "PT_CONFIRMED",
                    notifyTitle,
                    notifyContent,
                    "Booking",
                    booking.Id), ct);
            }
            else
            {
                booking.Status = BookingStatus.Rejected;
                booking.CancelledAt = DateTime.UtcNow;
                if (booking.Availability != null)
                {
                    booking.Availability.IsBooked = false;
                }
                if (booking.Membership != null)
                {
                    booking.Membership.RemainingSessions += 1;
                }

                var reasonText = string.IsNullOrWhiteSpace(reason) ? string.Empty : $" Lý do: {reason.Trim()}";
                const string notifyTitle = "Yêu cầu đặt lịch PT bị từ chối";
                var notifyContent = $"HLV đã từ chối yêu cầu lịch tập PT lúc {startLocalText} và hoàn lại 1 buổi tập cho bạn.{reasonText}";
                await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                    booking.Member.UserId,
                    "PT_REJECTED",
                    notifyTitle,
                    notifyContent,
                    "Booking",
                    booking.Id), ct);
            }

            await _unitOfWork.SaveChangesAsync(ct);
        }, IsolationLevel.Serializable, cancellationToken);
    }

    public async Task CompletePtSessionAsync(Guid trainerUserId, Guid bookingId, bool attended, CancellationToken cancellationToken = default)
    {
        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var trainer = await _trainerRepository.GetByUserIdAsync(trainerUserId, ct);
            if (trainer == null)
                throw new NotFoundException("Không tìm thấy hồ sơ HLV.");

            var booking = await _bookingRepository.GetByIdAndTrainerIdWithPtDetailsAsync(bookingId, trainer.Id, ct);
            if (booking == null)
                throw new NotFoundException("Không tìm thấy buổi tập PT.");

            if (booking.Status != BookingStatus.Confirmed)
                throw new ValidationException("Chỉ có thể xác nhận hoàn thành hoặc vắng mặt cho buổi tập PT đang ở trạng thái Đã xác nhận.");

            if (booking.Availability != null && SchedulingHelpers.Utc(booking.Availability.StartAt) > DateTime.UtcNow)
                throw new ValidationException("Buổi tập chưa bắt đầu, chưa thể xác nhận hoàn thành hoặc vắng mặt.");

            if (attended)
            {
                var hasValidCheckin = booking.Checkin != null;
                if (!hasValidCheckin && booking.Availability != null)
                {
                    var sessionVnDate = SchedulingHelpers.ToVietnamDate(booking.Availability.StartAt);
                    var dayFromUtc = sessionVnDate.Subtract(SchedulingHelpers.VietnamOffset);
                    var dayToUtc = sessionVnDate.AddDays(1).Subtract(SchedulingHelpers.VietnamOffset);
                    var checkedInTimes = await _checkinRepository.GetCheckedInMemberTimesOnDateAsync(
                        trainer.BranchId,
                        dayFromUtc,
                        dayToUtc,
                        new[] { booking.MemberId },
                        ct);
                    hasValidCheckin = checkedInTimes.ContainsKey(booking.MemberId);
                }

                if (!hasValidCheckin)
                {
                    throw new ValidationException("Hội viên chưa check-in tại chi nhánh trong ngày diễn ra buổi tập nên chưa thể xác nhận hoàn thành.");
                }
            }

            booking.Status = attended ? BookingStatus.Attended : BookingStatus.NoShow;

            var startLocalText = booking.Availability != null
                ? SchedulingHelpers.Utc(booking.Availability.StartAt).Add(SchedulingHelpers.VietnamOffset).ToString("HH:mm dd/MM/yyyy")
                : string.Empty;

            var title = attended ? "Hoàn thành buổi tập PT" : "Ghi nhận vắng mặt buổi PT";
            var content = attended
                ? $"Buổi tập PT lúc {startLocalText} đã được xác nhận hoàn thành. Hãy gửi đánh giá cho HLV nhé!"
                : $"Bạn được ghi nhận vắng mặt (No-show) ở buổi tập PT lúc {startLocalText}.";

            await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                booking.Member.UserId,
                attended ? "PT_COMPLETED" : "PT_NOSHOW",
                title,
                content,
                "Booking",
                booking.Id), ct);

            await _unitOfWork.SaveChangesAsync(ct);
        }, IsolationLevel.Serializable, cancellationToken);
    }

    public async Task CancelPtByTrainerAsync(Guid trainerUserId, Guid bookingId, string reason, CancellationToken cancellationToken = default)
    {
        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var trainer = await _trainerRepository.GetByUserIdAsync(trainerUserId, ct);
            if (trainer == null)
                throw new NotFoundException("Không tìm thấy hồ sơ HLV.");

            var booking = await _bookingRepository.GetByIdAndTrainerIdWithPtDetailsAsync(bookingId, trainer.Id, ct);
            if (booking == null)
                throw new NotFoundException("Không tìm thấy buổi tập PT.");

            if (booking.Status != BookingStatus.Pending && booking.Status != BookingStatus.Confirmed)
                throw new ValidationException("Chỉ có thể hủy lịch PT đang ở trạng thái Chờ duyệt hoặc Đã xác nhận.");

            booking.Status = BookingStatus.Cancelled;
            booking.CancelledAt = DateTime.UtcNow;

            if (booking.Availability != null)
            {
                booking.Availability.IsBooked = false;
            }

            if (booking.Membership != null)
            {
                booking.Membership.RemainingSessions += 1;
            }

            var startLocalText = booking.Availability != null
                ? SchedulingHelpers.Utc(booking.Availability.StartAt).Add(SchedulingHelpers.VietnamOffset).ToString("HH:mm dd/MM/yyyy")
                : string.Empty;
            var reasonText = string.IsNullOrWhiteSpace(reason) ? string.Empty : $" Lý do: {reason.Trim()}";
            const string cancelTitle = "HLV đã hủy lịch hẹn PT";
            var cancelContent = $"HLV đã hủy buổi tập PT lúc {startLocalText} và hoàn lại 1 buổi tập cho bạn.{reasonText}";

            await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                booking.Member.UserId,
                "PT_CANCELLED_BY_TRAINER",
                cancelTitle,
                cancelContent,
                "Booking",
                booking.Id), ct);

            await _unitOfWork.SaveChangesAsync(ct);
        }, IsolationLevel.Serializable, cancellationToken);
    }

    public async Task<int> ProcessPendingPtTimeoutsAsync(CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var timeoutHours = await GetPtConfirmTimeoutHoursAsync(null, ct);
            var thresholdUtc = DateTime.UtcNow.AddHours(timeoutHours);
            var overdueBookings = await _bookingRepository.GetPendingPtBookingsPastTimeoutAsync(thresholdUtc, ct);
            if (overdueBookings.Count == 0)
                return 0;

            var nowUtc = DateTime.UtcNow;

            foreach (var booking in overdueBookings)
            {
                booking.Status = BookingStatus.AutoCancelled;
                booking.CancelledAt = nowUtc;

                if (booking.Availability != null)
                {
                    booking.Availability.IsBooked = false;
                }

                if (booking.Membership != null)
                {
                    booking.Membership.RemainingSessions += 1;
                }

                var startLocalText = booking.Availability != null
                    ? SchedulingHelpers.Utc(booking.Availability.StartAt).Add(SchedulingHelpers.VietnamOffset).ToString("HH:mm dd/MM/yyyy")
                    : string.Empty;

                if (booking.Member != null)
                {
                    const string mTitle = "Yêu cầu đặt lịch PT tự động hủy do quá hạn";
                    var mContent = $"Yêu cầu tập PT lúc {startLocalText} đã tự hủy do quá thời hạn xác nhận trước {timeoutHours} giờ và hệ thống đã hoàn lại 1 buổi tập cho bạn.";
                    await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                        booking.Member.UserId,
                        "PT_AUTO_CANCELLED",
                        mTitle,
                        mContent,
                        "Booking",
                        booking.Id), ct);
                }

                if (booking.Availability?.Trainer != null)
                {
                    const string tTitle = "Yêu cầu PT tự hủy do quá hạn xác nhận";
                    var tContent = $"Yêu cầu tập PT của hội viên {booking.Member?.User?.FullName ?? "Hội viên"} lúc {startLocalText} đã tự động hủy do vượt mốc {timeoutHours} giờ trước giờ tập.";
                    await _notificationRepository.AddAsync(SchedulingHelpers.BuildNotification(
                        booking.Availability.Trainer.UserId,
                        "PT_AUTO_CANCELLED",
                        tTitle,
                        tContent,
                        "Booking",
                        booking.Id), ct);
                }
            }

            await _unitOfWork.SaveChangesAsync(ct);
            return overdueBookings.Count;
        }, IsolationLevel.Serializable, cancellationToken);
    }
}
