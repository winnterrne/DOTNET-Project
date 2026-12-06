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

public class ClassAttendanceService : IClassAttendanceService
{
    private readonly IClassSessionRepository _classSessionRepository;
    private readonly ITrainerRepository _trainerRepository;
    private readonly ICheckinRepository _checkinRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly IWaitlistEntryRepository _waitlistEntryRepository;
    private readonly IMembershipRepository _membershipRepository;
    private readonly INotificationRepository _notificationRepository;
    private readonly ISystemSettingService _settingService;
    private readonly IRealtimeNotifier _realtimeNotifier;
    private readonly BusinessRuleOptions _ruleOptions;
    private readonly IUnitOfWork _unitOfWork;

    public ClassAttendanceService(
        IClassSessionRepository classSessionRepository,
        ITrainerRepository trainerRepository,
        ICheckinRepository checkinRepository,
        IBookingRepository bookingRepository,
        IWaitlistEntryRepository waitlistEntryRepository,
        IMembershipRepository membershipRepository,
        INotificationRepository notificationRepository,
        ISystemSettingService settingService,
        IRealtimeNotifier realtimeNotifier,
        BusinessRuleOptions ruleOptions,
        IUnitOfWork unitOfWork)
    {
        _classSessionRepository = classSessionRepository;
        _trainerRepository = trainerRepository;
        _checkinRepository = checkinRepository;
        _bookingRepository = bookingRepository;
        _waitlistEntryRepository = waitlistEntryRepository;
        _membershipRepository = membershipRepository;
        _notificationRepository = notificationRepository;
        _settingService = settingService;
        _realtimeNotifier = realtimeNotifier;
        _ruleOptions = ruleOptions;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<ClassSessionDto>> GetTrainerSessionsAsync(
        Guid currentUserId,
        string? filter = null,
        CancellationToken cancellationToken = default)
    {
        var trainer = await _trainerRepository.GetByUserIdAsync(currentUserId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy hồ sơ Huấn luyện viên cho tài khoản hiện tại.");

        var sessions = await _classSessionRepository.GetSessionsWithDetailsAsync(
            branchId: null,
            classId: null,
            trainerId: trainer.Id,
            fromUtc: null,
            toUtc: null,
            status: null,
            cancellationToken: cancellationToken);

        var nowUtc = DateTime.UtcNow;
        var filtered = (filter ?? "all").Trim().ToLowerInvariant() switch
        {
            "upcoming" => sessions.Where(s =>
                !s.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) &&
                !s.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase) &&
                SchedulingHelpers.Utc(s.StartAt) > nowUtc),
            "tomark" or "pending" => sessions.Where(s =>
                !s.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) &&
                !s.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase) &&
                SchedulingHelpers.Utc(s.StartAt) <= nowUtc)
                .OrderByDescending(s => s.StartAt),
            "done" or "completed" => sessions.Where(s =>
                s.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(s => s.StartAt),
            _ => sessions.AsEnumerable()
        };

        var defaultCutoff = _ruleOptions.WaitlistCutoffHours > 0 ? _ruleOptions.WaitlistCutoffHours : 8;
        var cutoffHours = await _settingService.GetIntAsync("WAITLIST_CUTOFF_HOURS", defaultCutoff, trainer.BranchId, cancellationToken);
        return filtered.Select(s => MapSessionDto(s, cutoffHours)).ToList();
    }

    public async Task<ClassSessionDetailDto> GetSessionDetailAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var session = await _classSessionRepository.GetByIdWithDetailsAsync(sessionId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy buổi học với mã: {sessionId}");

        var defaultCancel = _ruleOptions.CancelDeadlineHours > 0 ? _ruleOptions.CancelDeadlineHours : 4;
        var defaultCutoff = _ruleOptions.WaitlistCutoffHours > 0 ? _ruleOptions.WaitlistCutoffHours : 8;
        var cancelDeadlineHours = await _settingService.GetIntAsync("CANCEL_DEADLINE_HOURS", defaultCancel, session.GymClass.BranchId, cancellationToken);
        var waitlistCutoffHours = await _settingService.GetIntAsync("WAITLIST_CUTOFF_HOURS", defaultCutoff, session.GymClass.BranchId, cancellationToken);

        var baseDto = MapSessionDto(session, waitlistCutoffHours);

        var activeBookings = session.Bookings
            .Where(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Attended || b.Status == BookingStatus.NoShow)
            .OrderBy(b => b.CreatedAt)
            .ToList();

        var isWithinStandbyWindow = (SchedulingHelpers.Utc(session.StartAt) - DateTime.UtcNow).TotalHours <= waitlistCutoffHours;
        var candidateWaitlist = session.WaitlistEntries
            .Where(w =>
                w.Status.Equals("WAITING", StringComparison.OrdinalIgnoreCase) ||
                (isWithinStandbyWindow && w.Status.Equals("EXPIRED", StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(w => w.PriorityLevel)
            .ThenBy(w => w.RegisteredAt)
            .ToList();

        var allMemberIds = activeBookings.Select(b => b.MemberId)
            .Concat(candidateWaitlist.Select(w => w.MemberId))
            .Distinct()
            .ToList();

        var sessionVnDate = SchedulingHelpers.ToVietnamDate(session.StartAt);
        var dayFromUtc = sessionVnDate.Subtract(SchedulingHelpers.VietnamOffset);
        var dayToUtc = sessionVnDate.AddDays(1).Subtract(SchedulingHelpers.VietnamOffset);

        var checkedInTimes = await _checkinRepository.GetCheckedInMemberTimesOnDateAsync(
            session.GymClass.BranchId,
            dayFromUtc,
            dayToUtc,
            allMemberIds,
            cancellationToken);

        var roster = activeBookings.Select(b =>
        {
            var activeCard = b.Member.MemberCards
                .FirstOrDefault(c => c.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                ?? b.Member.MemberCards.FirstOrDefault();

            var hasCheckin = b.Checkin != null || checkedInTimes.ContainsKey(b.MemberId);
            DateTime? checkInAt = b.Checkin != null
                ? SchedulingHelpers.Utc(b.Checkin.CheckInAt)
                : checkedInTimes.TryGetValue(b.MemberId, out var ts) ? SchedulingHelpers.Utc(ts) : null;

            return new SessionRosterItemDto
            {
                BookingId = b.Id,
                MemberId = b.MemberId,
                UserId = b.Member.UserId,
                MemberName = b.Member.User.FullName,
                MemberEmail = b.Member.User.Email,
                MemberPhone = b.Member.User.Phone,
                CardCode = activeCard?.CardCode,
                BookingStatus = b.Status.ToString(),
                HasCheckedInAtBranch = hasCheckin,
                CheckInAt = checkInAt,
                BookedAt = SchedulingHelpers.Utc(b.CreatedAt)
            };
        }).ToList();

        var orderedWaitlist = candidateWaitlist
            .Select((w, idx) =>
            {
                var hasCheckedIn = checkedInTimes.TryGetValue(w.MemberId, out var checkInTs);
                return SchedulingHelpers.MapWaitlistDto(w, idx + 1, hasCheckedIn, hasCheckedIn ? checkInTs : null);
            })
            .ToList();

        return new ClassSessionDetailDto
        {
            Id = baseDto.Id,
            ClassId = baseDto.ClassId,
            ClassName = baseDto.ClassName,
            Category = baseDto.Category,
            Color = baseDto.Color,
            BranchId = baseDto.BranchId,
            BranchName = baseDto.BranchName,
            TrainerId = baseDto.TrainerId,
            TrainerUserId = baseDto.TrainerUserId,
            TrainerName = baseDto.TrainerName,
            Room = baseDto.Room,
            Capacity = baseDto.Capacity,
            SessionDate = baseDto.SessionDate,
            StartAt = baseDto.StartAt,
            EndAt = baseDto.EndAt,
            DurationMinutes = baseDto.DurationMinutes,
            Status = baseDto.Status,
            BookedCount = baseDto.BookedCount,
            AvailableSlots = baseDto.AvailableSlots,
            WaitlistCount = baseDto.WaitlistCount,
            AttendanceConfirmed = baseDto.AttendanceConfirmed,
            AttendedCount = baseDto.AttendedCount,
            CanJoinWaitlist = baseDto.CanJoinWaitlist,
            HoursUntilStart = baseDto.HoursUntilStart,
            AverageRating = baseDto.AverageRating,
            ReviewCount = baseDto.ReviewCount,
            Roster = roster,
            Waitlist = orderedWaitlist,
            CancelDeadlineHours = cancelDeadlineHours,
            WaitlistCutoffHours = waitlistCutoffHours
        };
    }

    public async Task<ConfirmAttendanceResultDto> ConfirmAttendanceAsync(
        Guid sessionId,
        Guid currentUserId,
        string currentRole,
        ConfirmAttendanceRequest request,
        CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var session = await _classSessionRepository.GetByIdWithDetailsAsync(sessionId, ct)
                ?? throw new NotFoundException($"Không tìm thấy buổi học với mã: {sessionId}");

            if (!currentRole.Equals("ADMIN", StringComparison.OrdinalIgnoreCase))
            {
                var trainer = await _trainerRepository.GetByUserIdAsync(currentUserId, ct);
                if (trainer == null || trainer.Id != session.TrainerId)
                    throw new UnauthorizedAccessException("Bạn chỉ được phép điểm danh các buổi học do mình phụ trách.");
            }

            if (session.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase))
                throw new ValidationException("Không thể điểm danh buổi học đã bị hủy.");

            var nowUtc = DateTime.UtcNow;
            if (SchedulingHelpers.Utc(session.StartAt) > nowUtc)
                throw new ValidationException("Chỉ có thể điểm danh sau khi buổi học đã bắt đầu.");

            var targetBookings = session.Bookings
                .Where(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Attended || b.Status == BookingStatus.NoShow)
                .ToList();

            var selectedBookingIds = (request.AttendedBookingIds ?? new List<Guid>()).ToHashSet();
            var selectedMemberIds = (request.AttendedMemberIds ?? new List<Guid>()).ToHashSet();

            var sessionVnDate = SchedulingHelpers.ToVietnamDate(session.StartAt);
            var dayFromUtc = sessionVnDate.Subtract(SchedulingHelpers.VietnamOffset);
            var dayToUtc = sessionVnDate.AddDays(1).Subtract(SchedulingHelpers.VietnamOffset);

            var checkedInTimes = await _checkinRepository.GetCheckedInMemberTimesOnDateAsync(
                session.GymClass.BranchId,
                dayFromUtc,
                dayToUtc,
                targetBookings.Select(b => b.MemberId),
                ct);

            var attendedCount = 0;
            var noShowCount = 0;
            var rejectedNames = new List<string>();

            foreach (var booking in targetBookings)
            {
                var previousStatus = booking.Status;
                var isSelected = selectedBookingIds.Contains(booking.Id) || selectedMemberIds.Contains(booking.MemberId);
                var hasValidCheckin = booking.Checkin != null || checkedInTimes.ContainsKey(booking.MemberId);

                if (isSelected && hasValidCheckin)
                {
                    booking.Status = BookingStatus.Attended;
                    attendedCount++;

                    if (previousStatus != BookingStatus.Attended)
                    {
                        const string attTitle = "Đã xác nhận tham gia buổi học";
                        var attContent = $"Bạn đã được xác nhận tham gia lớp {session.GymClass.Name}. Hãy để lại đánh giá trải nghiệm buổi tập nhé!";
                        await _notificationRepository.AddAsync(
                            SchedulingHelpers.BuildNotification(
                                booking.Member.UserId,
                                "ATTENDANCE_CONFIRMED",
                                attTitle,
                                attContent,
                                "Booking",
                                booking.Id),
                            ct);
                    }
                }
                else
                {
                    if (isSelected && !hasValidCheckin)
                        rejectedNames.Add(booking.Member.User.FullName);

                    booking.Status = BookingStatus.NoShow;
                    noShowCount++;
                }

                _bookingRepository.Update(booking);
            }

            session.Status = "COMPLETED";
            _classSessionRepository.Update(session);
            await _unitOfWork.SaveChangesAsync(ct);

            var message = rejectedNames.Count > 0
                ? $"Đã lưu điểm danh ({attendedCount} có mặt, {noShowCount} vắng). {rejectedNames.Count} hội viên chưa check-in tại chi nhánh bị ghi vắng ({string.Join(", ", rejectedNames)})."
                : $"Đã xác nhận điểm danh thành công: {attendedCount} có mặt, {noShowCount} vắng.";

            return new ConfirmAttendanceResultDto
            {
                SessionId = session.Id,
                AttendedCount = attendedCount,
                NoShowCount = noShowCount,
                RejectedNotCheckedInCount = rejectedNames.Count,
                RejectedMemberNames = rejectedNames,
                Message = message
            };
        }, IsolationLevel.Serializable, cancellationToken);
    }

    /// <summary>
    /// Option A (Standby Walk-in): HLV đôn thủ công học viên từ Waitlist vào chỗ trống / chỗ NoShow khi điểm danh.
    /// Điều kiện bắt buộc: Học viên trong Waitlist đã Check-in tại chi nhánh trong ngày diễn ra buổi học.
    /// </summary>
    public async Task<StandbyPromoteResultDto> StandbyPromoteWaitlistAsync(
        Guid sessionId,
        Guid waitlistEntryId,
        Guid currentUserId,
        string currentRole,
        CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var session = await _classSessionRepository.GetByIdWithDetailsAsync(sessionId, ct)
                ?? throw new NotFoundException($"Không tìm thấy buổi học với mã: {sessionId}");

            if (!currentRole.Equals("ADMIN", StringComparison.OrdinalIgnoreCase))
            {
                var trainer = await _trainerRepository.GetByUserIdAsync(currentUserId, ct);
                if (trainer == null || trainer.Id != session.TrainerId)
                    throw new UnauthorizedAccessException("Bạn chỉ được phép đôn học viên dự bị cho buổi học do mình phụ trách.");
            }

            if (session.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase))
                throw new ValidationException("Không thể đôn học viên vào buổi học đã bị hủy.");

            var nowUtc = DateTime.UtcNow;
            var startUtc = SchedulingHelpers.Utc(session.StartAt);
            var endUtc = SchedulingHelpers.Utc(session.EndAt);
            if ((startUtc - nowUtc).TotalMinutes > 30)
                throw new ValidationException("Chỉ có thể đôn học viên dự bị trong vòng 30 phút trước giờ học hoặc khi điểm danh tại lớp.");

            var entry = session.WaitlistEntries.FirstOrDefault(w => w.Id == waitlistEntryId)
                ?? throw new NotFoundException($"Không tìm thấy mục danh sách chờ với mã: {waitlistEntryId}");

            if (entry.Status.Equals("PROMOTED", StringComparison.OrdinalIgnoreCase) ||
                entry.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase))
            {
                throw new ValidationException("Học viên hàng chờ này đã được xếp vào lớp hoặc đã hủy trước đó.");
            }

            // Tính số ghế thực tế đang có người giữ (Confirmed + Attended; KHÔNG tính NoShow)
            var occupiedSeats = session.Bookings.Count(b =>
                b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Attended);

            if (occupiedSeats >= session.GymClass.Capacity)
            {
                throw new ValidationException(
                    "Lớp hiện đang đủ sĩ số tham gia. Vui lòng đánh dấu Vắng (NoShow) cho học viên không đến trước khi đôn người dự bị.");
            }

            if (entry.Member.User.Status == UserStatus.Locked)
                throw new ValidationException($"Tài khoản của {entry.Member.User.FullName} đang bị khóa.");

            if (await _bookingRepository.HasActiveClassBookingAsync(entry.MemberId, session.Id, ct))
                throw new ValidationException("Học viên này đã có chỗ chính thức trong buổi học.");

            var sessionVnDateTime = startUtc.Add(SchedulingHelpers.VietnamOffset);
            var sessionVnDate = sessionVnDateTime.Date;
            var dayFromUtc = sessionVnDate.Subtract(SchedulingHelpers.VietnamOffset);
            var dayToUtc = sessionVnDate.AddDays(1).Subtract(SchedulingHelpers.VietnamOffset);

            var checkedInTimes = await _checkinRepository.GetCheckedInMemberTimesOnDateAsync(
                session.GymClass.BranchId,
                dayFromUtc,
                dayToUtc,
                new[] { entry.MemberId },
                ct);

            if (!checkedInTimes.ContainsKey(entry.MemberId))
            {
                throw new ValidationException(
                    $"Học viên {entry.Member.User.FullName} chưa check-in tại chi nhánh {session.GymClass.Branch?.Name} hôm nay nên không đủ điều kiện đôn dự bị tại lớp.");
            }

            var memberships = await _membershipRepository.GetByMemberIdWithPlanAndFreezeAsync(entry.MemberId, ct);
            var (ok, eligibleMembership, errorReason) = SchedulingHelpers.EvaluateMembershipForClass(
                memberships,
                session.GymClass.BranchId,
                session.GymClass.Branch?.Name ?? string.Empty,
                sessionVnDate);

            if (!ok || eligibleMembership == null)
                throw new ValidationException(errorReason ?? "Gói tập của học viên không còn đủ điều kiện tham gia lớp.");

            if (await _bookingRepository.HasTimeConflictAsync(entry.MemberId, startUtc, endUtc, null, ct))
                throw new ValidationException("Học viên đang có lịch học khác trùng khung giờ này.");

            if (eligibleMembership.Plan.MaxBookingsPerMonth > 0)
            {
                var usedInMonth = await _bookingRepository.CountMonthlyClassBookingsUsedAsync(
                    entry.MemberId, sessionVnDateTime.Year, sessionVnDateTime.Month, eligibleMembership.Id, ct);
                if (usedInMonth >= eligibleMembership.Plan.MaxBookingsPerMonth)
                    throw new ValidationException($"Học viên đã hết hạn mức {eligibleMembership.Plan.MaxBookingsPerMonth} lượt/tháng.");
            }

            entry.Status = "PROMOTED";
            _waitlistEntryRepository.Update(entry);

            var initialBookingStatus = startUtc <= nowUtc ? BookingStatus.Attended : BookingStatus.Confirmed;
            var promotedBooking = new Booking
            {
                MemberId = entry.MemberId,
                MembershipId = eligibleMembership.Id,
                Type = BookingType.Class,
                ClassSessionId = session.Id,
                Status = initialBookingStatus,
                CreatedAt = nowUtc
            };
            await _bookingRepository.AddAsync(promotedBooking, ct);

            var startLocal = sessionVnDateTime.ToString("HH:mm dd/MM/yyyy");
            const string title = "Được HLV đôn vào lớp (Standby)!";
            var content = $"Huấn luyện viên đã xếp bạn từ danh sách chờ vào lớp {session.GymClass.Name} lúc {startLocal} tại {session.GymClass.Room} vì có chỗ trống tại lớp.";

            await _notificationRepository.AddAsync(
                SchedulingHelpers.BuildNotification(
                    entry.Member.UserId,
                    "WAITLIST_STANDBY_PROMOTED",
                    title,
                    content,
                    "Booking",
                    promotedBooking.Id),
                ct);

            await _unitOfWork.SaveChangesAsync(ct);

            return new StandbyPromoteResultDto
            {
                SessionId = session.Id,
                WaitlistEntryId = entry.Id,
                BookingId = promotedBooking.Id,
                MemberId = entry.MemberId,
                MemberName = entry.Member.User.FullName,
                Message = $"Đã đôn học viên {entry.Member.User.FullName} từ danh sách chờ vào lớp thành công."
            };
        }, IsolationLevel.Serializable, cancellationToken);
    }

    private static ClassSessionDto MapSessionDto(ClassSession s, int waitlistCutoffHours)
    {
        var nowUtc = DateTime.UtcNow;
        var gc = s.GymClass;
        var (category, color) = SchedulingHelpers.InferCategoryAndColor(gc.Name, gc.Room);
        var startAt = SchedulingHelpers.Utc(s.StartAt);
        var endAt = SchedulingHelpers.Utc(s.EndAt);
        var duration = Math.Max(15, (int)Math.Round((endAt - startAt).TotalMinutes));

        var activeSeatBookings = s.Bookings?
            .Where(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Attended)
            .ToList() ?? new List<Booking>();

        var bookedCount = activeSeatBookings.Count;
        var attendedCount = activeSeatBookings.Count(b => b.Status == BookingStatus.Attended);
        var availableSlots = Math.Max(0, gc.Capacity - bookedCount);
        var waitCount = s.WaitlistEntries?.Count(w => w.Status.Equals("WAITING", StringComparison.OrdinalIgnoreCase)) ?? 0;
        var hoursUntilStart = (startAt - nowUtc).TotalHours;
        var isCancelled = s.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase);
        var isCompleted = s.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase);
        if (!isCancelled && hoursUntilStart <= 0.5)
        {
            waitCount += s.WaitlistEntries?.Count(w => w.Status.Equals("EXPIRED", StringComparison.OrdinalIgnoreCase)) ?? 0;
        }
        var reviews = gc.Reviews?.ToList() ?? new List<Review>();
        var avgRating = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.Rating), 1) : 5.0;

        return new ClassSessionDto
        {
            Id = s.Id,
            ClassId = s.ClassId,
            ClassName = gc.Name,
            Category = category,
            Color = color,
            BranchId = gc.BranchId,
            BranchName = gc.Branch?.Name ?? string.Empty,
            TrainerId = s.TrainerId,
            TrainerUserId = s.Trainer?.UserId ?? Guid.Empty,
            TrainerName = s.Trainer?.User?.FullName ?? string.Empty,
            Room = gc.Room,
            Capacity = gc.Capacity,
            SessionDate = s.SessionDate,
            StartAt = startAt,
            EndAt = endAt,
            DurationMinutes = duration,
            Status = s.Status.ToUpperInvariant(),
            BookedCount = bookedCount,
            AvailableSlots = availableSlots,
            WaitlistCount = waitCount,
            AttendanceConfirmed = isCompleted,
            AttendedCount = attendedCount,
            CanJoinWaitlist = !isCancelled && !isCompleted && bookedCount >= gc.Capacity && hoursUntilStart > waitlistCutoffHours,
            HoursUntilStart = Math.Round(hoursUntilStart, 2),
            AverageRating = avgRating,
            ReviewCount = reviews.Count
        };
    }
}
