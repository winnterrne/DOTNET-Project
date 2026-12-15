using DFGymCenter.Application.Common.Helpers;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.Common.Options;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

using INotificationService = DFGymCenter.Application.Common.Interfaces.INotificationService;

namespace DFGymCenter.Application.Services.Implementations;

public class GymClassService : IGymClassService
{
    private readonly IGymClassRepository _classRepository;
    private readonly IClassSessionRepository _classSessionRepository;
    private readonly ISessionRepository _sessionRepository;
    private readonly IWaitlistEntryRepository _waitlistEntryRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly ICheckinRepository _checkinRepository;
    private readonly IBranchRepository _branchRepository;
    private readonly ITrainerRepository _trainerRepository;
    private readonly ITrainerAvailabilityRepository _trainerAvailabilityRepository;
    private readonly IMemberRepository _memberRepository;
    private readonly INotificationRepository _notificationRepository;
    private readonly ISystemSettingService _settingService;
    private readonly IRealtimeNotifier _realtimeNotifier;
    private readonly BusinessRuleOptions _ruleOptions;
    private readonly IClassBookingService _classBookingService;
    private readonly INotificationService _notificationService;
    private readonly IAppDbContext _context;
    private readonly IUnitOfWork _unitOfWork;

    public GymClassService(
        IGymClassRepository classRepository,
        IClassSessionRepository classSessionRepository,
        ISessionRepository sessionRepository,
        IWaitlistEntryRepository waitlistEntryRepository,
        IBookingRepository bookingRepository,
        ICheckinRepository checkinRepository,
        IBranchRepository branchRepository,
        ITrainerRepository trainerRepository,
        ITrainerAvailabilityRepository trainerAvailabilityRepository,
        IMemberRepository memberRepository,
        INotificationRepository notificationRepository,
        ISystemSettingService settingService,
        IRealtimeNotifier realtimeNotifier,
        BusinessRuleOptions ruleOptions,
        IClassBookingService classBookingService,
        INotificationService notificationService,
        IAppDbContext context,
        IUnitOfWork unitOfWork)
    {
        _classRepository = classRepository;
        _classSessionRepository = classSessionRepository;
        _sessionRepository = sessionRepository;
        _waitlistEntryRepository = waitlistEntryRepository;
        _bookingRepository = bookingRepository;
        _checkinRepository = checkinRepository;
        _branchRepository = branchRepository;
        _trainerRepository = trainerRepository;
        _trainerAvailabilityRepository = trainerAvailabilityRepository;
        _memberRepository = memberRepository;
        _notificationRepository = notificationRepository;
        _settingService = settingService;
        _realtimeNotifier = realtimeNotifier;
        _ruleOptions = ruleOptions;
        _classBookingService = classBookingService;
        _notificationService = notificationService;
        _context = context;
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

    // ================= OOAD RICH CLASS & SESSION MANAGEMENT =================

    public async Task<IReadOnlyList<GymClassDetailDto>> GetAllClassDetailsAsync(
        Guid? branchId = null,
        Guid? trainerId = null,
        CancellationToken cancellationToken = default)
    {
        var classes = await _classRepository.GetAllWithDetailsAsync(branchId, trainerId, cancellationToken);
        return classes.Select(MapClassDetailDto).ToList();
    }

    public async Task<GymClassDetailDto> GetClassDetailByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var gymClass = await _classRepository.GetByIdWithDetailsAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy lớp học nhóm với mã: {id}");
        return MapClassDetailDto(gymClass);
    }

    public async Task<GymClassDetailDto> CreateGymClassAsync(
        CreateGymClassRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ValidationException("Tên lớp học không được để trống.");
        if (string.IsNullOrWhiteSpace(request.Room))
            throw new ValidationException("Phòng tập không được để trống.");
        if (request.Capacity <= 0)
            throw new ValidationException("Sĩ số tối đa phải lớn hơn 0.");

        var branch = await _branchRepository.GetByIdAsync(request.BranchId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy chi nhánh với mã: {request.BranchId}");

        if (!branch.IsActive || !branch.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException($"Chi nhánh {branch.Name} hiện đang tạm ngưng hoạt động.");

        var resolvedRoom = BranchRoomsHelper.ResolveValidBranchRoom(branch, request.Room);

        var trainer = await ResolveTrainerAsync(request.TrainerId, cancellationToken);
        if (trainer.User?.Status == UserStatus.Locked)
            throw new ValidationException("Tài khoản Huấn luyện viên đang bị khóa, không thể phân công.");
        ValidateTrainerBelongsToBranch(trainer, branch.Id, branch.Name);

        var startTime = SchedulingHelpers.ParseTimeSpan(request.StartTime, "Giờ bắt đầu");
        var endTime = ResolveEndTime(startTime, request.EndTime, request.DurationMinutes);
        var days = SchedulingHelpers.NormalizeDaysOfWeek(request.DayOfWeek, request.DaysOfWeek);

        await ValidateClassScheduleConflictsAsync(
            branch.Id, trainer.Id, resolvedRoom, days, startTime, endTime, excludeClassId: null, cancellationToken);

        var gymClass = new GymClass
        {
            BranchId = branch.Id,
            TrainerId = trainer.Id,
            Name = request.Name.Trim(),
            Room = resolvedRoom,
            Capacity = request.Capacity,
            DayOfWeek = days[0],
            StartTime = startTime,
            EndTime = endTime
        };

        await _classRepository.AddAsync(gymClass, cancellationToken);

        var weeks = Math.Clamp(request.GenerateWeeks, 1, 12);
        var generatedSessions = await BuildNonConflictingSessionsAsync(
            gymClass, trainer.Id, branch.Id, gymClass.Room, days, weeks, cancellationToken);

        foreach (var session in generatedSessions)
            await _classSessionRepository.AddAsync(session, cancellationToken);

        const string assignTitle = "Bạn được phân công lớp học mới";
        var assignContent = $"Lớp {gymClass.Name} tại {branch.Name} ({gymClass.Room}), khung giờ {startTime:hh\\:mm}–{endTime:hh\\:mm} (đã tạo {generatedSessions.Count} buổi học).";
        await _notificationRepository.AddAsync(
            SchedulingHelpers.BuildNotification(
                trainer.UserId,
                "CLASS_ASSIGNED",
                assignTitle,
                assignContent,
                "GymClass",
                gymClass.Id),
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
       

        var saved = await _classRepository.GetByIdWithDetailsAsync(gymClass.Id, cancellationToken) ?? gymClass;
        return MapClassDetailDto(saved);
    }

    public async Task<GymClassDetailDto> UpdateGymClassAsync(
        Guid id,
        UpdateGymClassRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ValidationException("Tên lớp học không được để trống.");
        if (string.IsNullOrWhiteSpace(request.Room))
            throw new ValidationException("Phòng tập không được để trống.");
        if (request.Capacity <= 0)
            throw new ValidationException("Sĩ số tối đa phải lớn hơn 0.");

        var gymClass = await _classRepository.GetByIdWithDetailsAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy lớp học với mã: {id}");

        var branch = await _branchRepository.GetByIdAsync(request.BranchId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy chi nhánh với mã: {request.BranchId}");

        var resolvedRoom = BranchRoomsHelper.ResolveValidBranchRoom(branch, request.Room);

        var newTrainer = await ResolveTrainerAsync(request.TrainerId, cancellationToken);
        if (newTrainer.User?.Status == UserStatus.Locked)
            throw new ValidationException("Tài khoản Huấn luyện viên đang bị khóa.");
        ValidateTrainerBelongsToBranch(newTrainer, branch.Id, branch.Name);

        var startTime = SchedulingHelpers.ParseTimeSpan(request.StartTime, "Giờ bắt đầu");
        var endTime = ResolveEndTime(startTime, request.EndTime, request.DurationMinutes);
        var days = SchedulingHelpers.NormalizeDaysOfWeek(request.DayOfWeek, request.DaysOfWeek);

        await ValidateClassScheduleConflictsAsync(
            branch.Id, newTrainer.Id, resolvedRoom, days, startTime, endTime, excludeClassId: gymClass.Id, cancellationToken);

        var previousTrainerId = gymClass.TrainerId;
        var previousRoom = gymClass.Room;
        var previousStartTime = gymClass.StartTime;
        var previousEndTime = gymClass.EndTime;

        gymClass.BranchId = branch.Id;
        gymClass.TrainerId = newTrainer.Id;
        gymClass.Name = request.Name.Trim();
        gymClass.Room = resolvedRoom;
        gymClass.Capacity = request.Capacity;
        gymClass.DayOfWeek = days[0];
        gymClass.StartTime = startTime;
        gymClass.EndTime = endTime;
        _classRepository.Update(gymClass);

        var nowUtc = DateTime.UtcNow;
        var futureSessions = gymClass.Sessions
            .Where(s => SchedulingHelpers.Utc(s.StartAt) > nowUtc &&
                        !s.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) &&
                        !s.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var scheduleChanged = previousRoom != gymClass.Room ||
                              previousStartTime != startTime ||
                              previousEndTime != endTime ||
                              days.Count > 1;

        foreach (var fs in futureSessions)
        {
            var hasActiveSeats = await _bookingRepository.CountConfirmedSeatsAsync(fs.Id, cancellationToken) > 0;
            var hasWaitlist = (await _waitlistEntryRepository.GetWaitingBySessionOrderedAsync(fs.Id, cancellationToken)).Count > 0;

            if (!hasActiveSeats && !hasWaitlist && (request.RegenerateFutureSessions || scheduleChanged))
            {
                _classSessionRepository.Delete(fs);
                gymClass.Sessions.Remove(fs);
            }
            else
            {
                fs.TrainerId = newTrainer.Id;
                _classSessionRepository.Update(fs);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (request.RegenerateFutureSessions)
        {
            var weeks = Math.Clamp(request.GenerateWeeks, 1, 12);
            var addedSessions = await BuildNonConflictingSessionsAsync(
                gymClass, newTrainer.Id, branch.Id, gymClass.Room, days, weeks, cancellationToken);

            foreach (var session in addedSessions)
                await _classSessionRepository.AddAsync(session, cancellationToken);
        }

        string? notifyTitle = null;
        string? notifyContent = null;
        if (previousTrainerId != newTrainer.Id)
        {
            notifyTitle = "Bạn được phân công phụ trách lớp học";
            notifyContent = $"Lớp {gymClass.Name} tại {branch.Name} ({gymClass.Room}), {startTime:hh\\:mm}–{endTime:hh\\:mm} đã được phân công cho bạn.";
            await _notificationRepository.AddAsync(
                SchedulingHelpers.BuildNotification(
                    newTrainer.UserId,
                    "CLASS_ASSIGNED",
                    notifyTitle,
                    notifyContent,
                    "GymClass",
                    gymClass.Id),
                cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

   

        var updated = await _classRepository.GetByIdWithDetailsAsync(gymClass.Id, cancellationToken) ?? gymClass;
        return MapClassDetailDto(updated);
    }

    public async Task DeleteClassAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var gymClass = await _classRepository.GetByIdWithDetailsAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy lớp học với mã: {id}");

        var nowUtc = DateTime.UtcNow;
        var hasHistory = false;
        var notifs = new List<(Guid UserId, string Title, string Content)>();

        foreach (var s in gymClass.Sessions)
        {
            var sessionWithBookings = await _classSessionRepository.GetByIdWithDetailsAsync(s.Id, cancellationToken);
            if (sessionWithBookings == null) continue;

            if (SchedulingHelpers.Utc(sessionWithBookings.StartAt) > nowUtc &&
                !sessionWithBookings.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) &&
                !sessionWithBookings.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase))
            {
                var sessionNotifs = await CancelSessionInternalAsync(sessionWithBookings, "Lớp học ngừng hoạt động", cancellationToken);
                notifs.AddRange(sessionNotifs);
            }

            if (sessionWithBookings.Bookings.Count > 0)
                hasHistory = true;
        }

        if (!hasHistory && gymClass.Reviews.Count == 0 && gymClass.Sessions.Count == 0)
        {
            _classRepository.Delete(gymClass);
        }
        else
        {
            gymClass.IsActive = false;
            _classRepository.Update(gymClass);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

    
    }

    public async Task<IReadOnlyList<ClassSessionDto>> GenerateSessionsAsync(
        Guid classId,
        GenerateSessionsRequest request,
        CancellationToken cancellationToken = default)
    {
        var gymClass = await _classRepository.GetByIdWithDetailsAsync(classId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy lớp học với mã: {classId}");

        var days = request.DaysOfWeek != null && request.DaysOfWeek.Count > 0
            ? SchedulingHelpers.NormalizeDaysOfWeek(null, request.DaysOfWeek)
            : new List<int> { gymClass.DayOfWeek == 7 ? 0 : gymClass.DayOfWeek };

        var weeks = Math.Clamp(request.Weeks, 1, 12);
        var createdSessions = await BuildNonConflictingSessionsAsync(
            gymClass, gymClass.TrainerId, gymClass.BranchId, gymClass.Room, days, weeks, cancellationToken);

        foreach (var s in createdSessions)
            await _classSessionRepository.AddAsync(s, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var waitlistCutoffHours = await GetWaitlistCutoffHoursAsync(gymClass.BranchId, cancellationToken);

        var result = new List<ClassSessionDto>();
        foreach (var s in createdSessions)
        {
            var hydrated = await _classSessionRepository.GetByIdWithDetailsAsync(s.Id, cancellationToken);
            if (hydrated != null)
                result.Add(MapSessionDto(hydrated, null, waitlistCutoffHours));
        }

        return result;
    }

    public async Task<IReadOnlyList<ClassSessionDto>> GetSessionsAsync(
        Guid? branchId = null,
        Guid? classId = null,
        Guid? trainerId = null,
        DateTime? from = null,
        DateTime? to = null,
        string? status = null,
        Guid? currentUserId = null,
        CancellationToken cancellationToken = default)
    {
        await _classBookingService.ProcessWaitlistCutoffAsync(cancellationToken);

        var waitlistCutoffHours = await GetWaitlistCutoffHoursAsync(branchId, cancellationToken);

        Guid? currentMemberId = null;
        if (currentUserId.HasValue)
        {
            var member = await _memberRepository.GetByUserIdAsync(currentUserId.Value, cancellationToken);
            currentMemberId = member?.Id;
        }

        var sessions = await _classSessionRepository.GetSessionsWithDetailsAsync(
            branchId, classId, trainerId, from, to, status, cancellationToken);

        return sessions.Select(s => MapSessionDto(s, currentMemberId, waitlistCutoffHours)).ToList();
    }

    public async Task<ClassSessionDetailDto> GetSessionDetailAsync(
        Guid sessionId,
        Guid? currentUserId = null,
        CancellationToken cancellationToken = default)
    {
        await _classBookingService.ProcessWaitlistCutoffAsync(cancellationToken);

        var session = await _classSessionRepository.GetByIdWithDetailsAsync(sessionId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy buổi học với mã: {sessionId}");

        Guid? currentMemberId = null;
        if (currentUserId.HasValue)
        {
            var member = await _memberRepository.GetByUserIdAsync(currentUserId.Value, cancellationToken);
            currentMemberId = member?.Id;
        }

        var cancelDeadlineHours = await GetCancelDeadlineHoursAsync(session.GymClass.BranchId, cancellationToken);
        var waitlistCutoffHours = await GetWaitlistCutoffHoursAsync(session.GymClass.BranchId, cancellationToken);

        var baseDto = MapSessionDto(session, currentMemberId, waitlistCutoffHours);

        var activeBookings = session.Bookings
            .Where(b =>
                b.Status == BookingStatus.Confirmed ||
                b.Status == BookingStatus.Attended ||
                b.Status == BookingStatus.NoShow)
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
            MyBookingId = baseDto.MyBookingId,
            MyBookingStatus = baseDto.MyBookingStatus,
            MyWaitlistEntryId = baseDto.MyWaitlistEntryId,
            MyWaitlistPosition = baseDto.MyWaitlistPosition,
            Roster = roster,
            Waitlist = orderedWaitlist,
            CancelDeadlineHours = cancelDeadlineHours,
            WaitlistCutoffHours = waitlistCutoffHours
        };
    }

    public async Task<ClassSessionDto> RescheduleSessionAsync(
        Guid sessionId,
        RescheduleSessionRequest request,
        CancellationToken cancellationToken = default)
    {
        var session = await _classSessionRepository.GetByIdWithDetailsAsync(sessionId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy buổi học với mã: {sessionId}");

        if (session.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) ||
            session.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException("Không thể đổi lịch buổi học đã hủy hoặc đã hoàn thành.");
        }

        var startTime = SchedulingHelpers.ParseTimeSpan(request.StartTime, "Giờ bắt đầu mới");
        var defaultDuration = Math.Max(15, (int)Math.Round((session.EndAt - session.StartAt).TotalMinutes));
        var endTime = ResolveEndTime(startTime, request.EndTime, request.DurationMinutes ?? defaultDuration);

        var newDateVn = request.SessionDate.Date;
        var newStartUtc = newDateVn.Add(startTime).Subtract(SchedulingHelpers.VietnamOffset);
        var newEndUtc = newDateVn.Add(endTime).Subtract(SchedulingHelpers.VietnamOffset);

        if (newStartUtc <= DateTime.UtcNow)
            throw new ValidationException("Thời gian học mới phải nằm ở tương lai.");

        var sessionBranch = session.GymClass.Branch;
        string targetRoom;
        if (string.IsNullOrWhiteSpace(request.Room))
        {
            targetRoom = session.GymClass.Room;
        }
        else
        {
            sessionBranch ??= await _branchRepository.GetByIdAsync(session.GymClass.BranchId, cancellationToken)
                ?? throw new NotFoundException($"Không tìm thấy chi nhánh với mã: {session.GymClass.BranchId}");
            targetRoom = BranchRoomsHelper.ResolveValidBranchRoom(sessionBranch, request.Room);
        }
        var branchName = sessionBranch?.Name ?? "chi nhánh";

        var previousTrainerUserId = session.Trainer.UserId;
        var targetTrainer = request.TrainerId.HasValue && request.TrainerId.Value != Guid.Empty
            ? await ResolveTrainerAsync(request.TrainerId.Value, cancellationToken)
            : session.Trainer;

        if (targetTrainer.User?.Status == UserStatus.Locked)
            throw new ValidationException("Huấn luyện viên được chọn hiện đang bị khóa tài khoản.");

        if (request.TrainerId.HasValue && request.TrainerId.Value != Guid.Empty)
        {
            sessionBranch ??= await _branchRepository.GetByIdAsync(session.GymClass.BranchId, cancellationToken)
                ?? throw new NotFoundException($"Không tìm thấy chi nhánh với mã: {session.GymClass.BranchId}");
            ValidateTrainerBelongsToBranch(targetTrainer, session.GymClass.BranchId, sessionBranch.Name);
            branchName = sessionBranch.Name;
        }

        var sameClassSessions = await _classSessionRepository.GetSessionsWithDetailsAsync(
            classId: session.ClassId,
            fromUtc: newStartUtc,
            toUtc: newEndUtc,
            cancellationToken: cancellationToken);

        if (sameClassSessions.Any(other =>
            other.Id != session.Id &&
            !other.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) &&
            SchedulingHelpers.Utc(other.StartAt) < newEndUtc &&
            newStartUtc < SchedulingHelpers.Utc(other.EndAt)))
        {
            throw new ValidationException($"Lớp '{session.GymClass.Name}' đã có buổi học khác trùng khung giờ này.");
        }

        var branchSessions = await _classSessionRepository.GetSessionsWithDetailsAsync(
            branchId: session.GymClass.BranchId,
            fromUtc: newStartUtc,
            toUtc: newEndUtc,
            cancellationToken: cancellationToken);

        var roomConflict = branchSessions.FirstOrDefault(other =>
            other.Id != session.Id &&
            !other.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) &&
            other.GymClass.Room.Trim().Equals(targetRoom, StringComparison.OrdinalIgnoreCase) &&
            SchedulingHelpers.Utc(other.StartAt) < newEndUtc &&
            newStartUtc < SchedulingHelpers.Utc(other.EndAt));

        if (roomConflict != null)
        {
            var otherStartVn = SchedulingHelpers.Utc(roomConflict.StartAt).Add(SchedulingHelpers.VietnamOffset);
            var otherEndVn = SchedulingHelpers.Utc(roomConflict.EndAt).Add(SchedulingHelpers.VietnamOffset);
            throw new ValidationException(
                $"Phòng '{targetRoom}' tại {branchName} đã có lớp '{roomConflict.GymClass.Name}' ({otherStartVn:HH:mm}–{otherEndVn:HH:mm}) trùng khung giờ.");
        }

        if (!session.GymClass.Room.Trim().Equals(targetRoom, StringComparison.OrdinalIgnoreCase))
        {
            var otherClassSessions = await _classSessionRepository.GetSessionsWithDetailsAsync(
                classId: session.ClassId,
                fromUtc: DateTime.UtcNow,
                cancellationToken: cancellationToken);

            foreach (var other in otherClassSessions)
            {
                if (other.Id == session.Id ||
                    other.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) ||
                    other.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase))
                    continue;

                var otherStartUtc = SchedulingHelpers.Utc(other.StartAt);
                var otherEndUtc = SchedulingHelpers.Utc(other.EndAt);
                if (await _classSessionRepository.HasRoomConflictAsync(
                    session.GymClass.BranchId, targetRoom, otherStartUtc, otherEndUtc, other.Id, cancellationToken))
                {
                    var otherStartVn = otherStartUtc.Add(SchedulingHelpers.VietnamOffset);
                    throw new ValidationException(
                        $"Không thể đổi phòng lớp sang '{targetRoom}' vì buổi học khác của lớp ({otherStartVn:HH:mm dd/MM/yyyy}) bị trùng phòng với lớp khác.");
                }
            }
        }

        var trainerSessions = await _classSessionRepository.GetSessionsWithDetailsAsync(
            trainerId: targetTrainer.Id,
            fromUtc: newStartUtc,
            toUtc: newEndUtc,
            cancellationToken: cancellationToken);

        var trainerConflict = trainerSessions.FirstOrDefault(other =>
            other.Id != session.Id &&
            !other.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) &&
            SchedulingHelpers.Utc(other.StartAt) < newEndUtc &&
            newStartUtc < SchedulingHelpers.Utc(other.EndAt));

        if (trainerConflict != null)
        {
            var otherStartVn = SchedulingHelpers.Utc(trainerConflict.StartAt).Add(SchedulingHelpers.VietnamOffset);
            var otherEndVn = SchedulingHelpers.Utc(trainerConflict.EndAt).Add(SchedulingHelpers.VietnamOffset);
            throw new ValidationException(
                $"Huấn luyện viên {targetTrainer.User?.FullName} đã có lịch dạy lớp '{trainerConflict.GymClass.Name}' tại {trainerConflict.GymClass.Branch.Name} ({otherStartVn:HH:mm}–{otherEndVn:HH:mm}) trùng khung giờ.");
        }

        if (await HasBookedPtConflictAsync(targetTrainer.Id, newStartUtc, newEndUtc, cancellationToken))
        {
            throw new ValidationException($"Huấn luyện viên {targetTrainer.User?.FullName} đã có lịch hẹn PT 1-kèm-1 trùng khung giờ.");
        }

        var oldTimeText = SchedulingHelpers.Utc(session.StartAt).Add(SchedulingHelpers.VietnamOffset).ToString("HH:mm dd/MM/yyyy");
        var newTimeText = newStartUtc.Add(SchedulingHelpers.VietnamOffset).ToString("HH:mm dd/MM/yyyy");

        session.SessionDate = newDateVn;
        session.StartAt = newStartUtc;
        session.EndAt = newEndUtc;
        session.TrainerId = targetTrainer.Id;
        _classSessionRepository.Update(session);

        if (!session.GymClass.Room.Trim().Equals(targetRoom, StringComparison.OrdinalIgnoreCase))
        {
            session.GymClass.Room = targetRoom;
            _classRepository.Update(session.GymClass);
        }

        var changeMsg = $"Buổi học {session.GymClass.Name} đã được đổi lịch từ {oldTimeText} sang {newTimeText} tại {targetRoom} ({branchName}).";
        var notifs = new List<(Guid UserId, string Title, string Content)>();

        foreach (var b in session.Bookings.Where(x => x.Status == BookingStatus.Confirmed))
        {
            const string t = "Buổi học được đổi lịch";
            await _notificationRepository.AddAsync(
                SchedulingHelpers.BuildNotification(b.Member.UserId, "SESSION_RESCHEDULED", t, changeMsg, "ClassSession", session.Id),
                cancellationToken);
            notifs.Add((b.Member.UserId, t, changeMsg));
        }

        foreach (var w in session.WaitlistEntries.Where(x => x.Status.Equals("WAITING", StringComparison.OrdinalIgnoreCase)))
        {
            const string t = "Buổi học đang chờ được đổi lịch";
            await _notificationRepository.AddAsync(
                SchedulingHelpers.BuildNotification(w.Member.UserId, "SESSION_RESCHEDULED", t, changeMsg, "ClassSession", session.Id),
                cancellationToken);
            notifs.Add((w.Member.UserId, t, changeMsg));
        }

        const string trainerTitle = "Lịch dạy buổi học đã thay đổi";
        await _notificationRepository.AddAsync(
            SchedulingHelpers.BuildNotification(targetTrainer.UserId, "SESSION_RESCHEDULED", trainerTitle, changeMsg, "ClassSession", session.Id),
            cancellationToken);
        notifs.Add((targetTrainer.UserId, trainerTitle, changeMsg));

        if (previousTrainerUserId != targetTrainer.UserId)
        {
            const string prevTitle = "Buổi dạy đã chuyển cho HLV khác";
            var prevMsg = $"Buổi học {session.GymClass.Name} lúc {oldTimeText} đã được phân công cho HLV khác.";
            await _notificationRepository.AddAsync(
                SchedulingHelpers.BuildNotification(previousTrainerUserId, "SESSION_REASSIGNED", prevTitle, prevMsg, "ClassSession", session.Id),
                cancellationToken);
            notifs.Add((previousTrainerUserId, prevTitle, prevMsg));
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);


        var updated = await _classSessionRepository.GetByIdWithDetailsAsync(session.Id, cancellationToken) ?? session;
        var cutoff = await GetWaitlistCutoffHoursAsync(updated.GymClass.BranchId, cancellationToken);
        return MapSessionDto(updated, null, cutoff);
    }

    public async Task<ClassSessionDto> CancelSessionAsync(
        Guid sessionId,
        CancelSessionRequest request,
        CancellationToken cancellationToken = default)
    {
        var session = await _classSessionRepository.GetByIdWithDetailsAsync(sessionId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy buổi học với mã: {sessionId}");

        if (session.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException("Buổi học này đã được hủy trước đó.");

        if (session.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException("Không thể hủy buổi học đã hoàn thành.");

        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? "Lịch học thay đổi hoặc sự cố vận hành phòng tập"
            : request.Reason.Trim();

        var notifs = await CancelSessionInternalAsync(session, reason, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

   

        var updated = await _classSessionRepository.GetByIdWithDetailsAsync(session.Id, cancellationToken) ?? session;
        var cutoff = await GetWaitlistCutoffHoursAsync(updated.GymClass.BranchId, cancellationToken);
        return MapSessionDto(updated, null, cutoff);
    }

    // ================= DOTNET LEGACY COMPATIBILITY METHODS =================

    public async Task<IReadOnlyList<ClassDto>> GetAllClassesAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        var classes = await _classRepository.GetAllWithDetailsAsync(branchId, cancellationToken);
        return classes.Select(MapToClassDto).ToList();
    }

    public async Task<ClassDto> GetClassByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var gymClass = await _classRepository.GetByIdWithDetailsAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy lớp học với mã: {id}");
        return MapToClassDto(gymClass);
    }

    public async Task<ClassDto> CreateClassAsync(CreateClassRequest request, CancellationToken cancellationToken = default)
    {
        ValidateClassTime(request.StartTime, request.EndTime);

        if (request.Capacity <= 0)
            throw new ValidationException("Sức chứa lớp học phải lớn hơn 0.");

        if (request.DayOfWeek < 0 || request.DayOfWeek > 6)
            throw new ValidationException("Thứ trong tuần không hợp lệ (0 = Chủ nhật, 1 = Thứ hai, ..., 6 = Thứ bảy).");

        var branch = await _context.Branches
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == request.BranchId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy chi nhánh với mã: {request.BranchId}");

        var resolvedRoom = BranchRoomsHelper.ResolveValidBranchRoom(branch, request.Room);

        var trainer = await _context.Trainers
            .AsNoTracking()
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.Id == request.TrainerId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy huấn luyện viên với mã: {request.TrainerId}");

        ValidateTrainerBelongsToBranch(trainer, branch.Id, branch.Name);

        var gymClass = new GymClass
        {
            BranchId = request.BranchId,
            TrainerId = request.TrainerId,
            Name = request.Name.Trim(),
            Room = resolvedRoom,
            Capacity = request.Capacity,
            DayOfWeek = request.DayOfWeek,
            StartTime = request.StartTime,
            EndTime = request.EndTime
        };

        await _classRepository.AddAsync(gymClass, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetClassByIdAsync(gymClass.Id, cancellationToken);
    }

    public async Task<ClassDto> UpdateClassAsync(Guid id, UpdateClassRequest request, CancellationToken cancellationToken = default)
    {
        var gymClass = await _classRepository.GetByIdWithDetailsAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy lớp học với mã: {id}");

        var newStartTime = request.StartTime ?? gymClass.StartTime;
        var newEndTime = request.EndTime ?? gymClass.EndTime;
        ValidateClassTime(newStartTime, newEndTime);

        if (request.Capacity.HasValue && request.Capacity.Value <= 0)
            throw new ValidationException("Sức chứa lớp học phải lớn hơn 0.");

        if (request.DayOfWeek.HasValue && (request.DayOfWeek.Value < 0 || request.DayOfWeek.Value > 6))
            throw new ValidationException("Thứ trong tuần không hợp lệ (0 = Chủ nhật, 1 = Thứ hai, ..., 6 = Thứ bảy).");

        Branch? targetBranch = null;
        if (request.BranchId.HasValue && request.BranchId.Value != gymClass.BranchId)
        {
            targetBranch = await _context.Branches
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == request.BranchId.Value, cancellationToken)
                ?? throw new NotFoundException($"Không tìm thấy chi nhánh với mã: {request.BranchId.Value}");
            gymClass.BranchId = request.BranchId.Value;
        }

        Trainer? targetTrainer = null;
        if (request.TrainerId.HasValue && request.TrainerId.Value != gymClass.TrainerId)
        {
            targetTrainer = await _context.Trainers
                .AsNoTracking()
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.Id == request.TrainerId.Value, cancellationToken)
                ?? throw new NotFoundException($"Không tìm thấy huấn luyện viên với mã: {request.TrainerId.Value}");
            gymClass.TrainerId = request.TrainerId.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.Name)) gymClass.Name = request.Name.Trim();
        if (request.BranchId.HasValue || !string.IsNullOrWhiteSpace(request.Room) || request.TrainerId.HasValue)
        {
            targetBranch ??= gymClass.Branch
                ?? await _context.Branches
                    .AsNoTracking()
                    .FirstOrDefaultAsync(b => b.Id == gymClass.BranchId, cancellationToken)
                ?? throw new NotFoundException($"Không tìm thấy chi nhánh với mã: {gymClass.BranchId}");
        }

        if (request.BranchId.HasValue || request.TrainerId.HasValue)
        {
            targetTrainer ??= gymClass.Trainer
                ?? await _context.Trainers
                    .AsNoTracking()
                    .Include(t => t.User)
                    .FirstOrDefaultAsync(t => t.Id == gymClass.TrainerId, cancellationToken)
                ?? throw new NotFoundException($"Không tìm thấy huấn luyện viên với mã: {gymClass.TrainerId}");

            ValidateTrainerBelongsToBranch(targetTrainer, targetBranch!.Id, targetBranch.Name);
        }

        if (request.BranchId.HasValue || !string.IsNullOrWhiteSpace(request.Room))
        {
            var effectiveRoom = !string.IsNullOrWhiteSpace(request.Room)
                ? request.Room
                : gymClass.Room;
            gymClass.Room = BranchRoomsHelper.ResolveValidBranchRoom(targetBranch!, effectiveRoom);
        }
        if (request.Capacity.HasValue) gymClass.Capacity = request.Capacity.Value;
        if (request.DayOfWeek.HasValue) gymClass.DayOfWeek = request.DayOfWeek.Value;

        gymClass.StartTime = newStartTime;
        gymClass.EndTime = newEndTime;

        _classRepository.Update(gymClass);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetClassByIdAsync(gymClass.Id, cancellationToken);
    }

    public async Task<GenerateSessionsResultDto> GenerateSessionsAsync(Guid classId, CancellationToken cancellationToken = default)
    {
        var gymClass = await _classRepository.GetByIdWithDetailsAsync(classId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy lớp học với mã: {classId}");

        int weeksAhead = 4;
        var setting = await _context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SettingKey == "CLASS_GENERATE_WEEKS_AHEAD", cancellationToken);

        if (setting != null && int.TryParse(setting.SettingValue, out int parsedWeeks) && parsedWeeks > 0)
            weeksAhead = parsedWeeks;

        var nowUtc = DateTime.UtcNow;
        var todayVn = SchedulingHelpers.ToVietnamDate(nowUtc);
        var targetEndDateVn = todayVn.AddDays(weeksAhead * 7);
        var lastSessionDate = await _sessionRepository.GetLastSessionDateAsync(classId, cancellationToken);
        var lastSessionDateVn = lastSessionDate.HasValue
            ? SchedulingHelpers.ToVietnamDate(lastSessionDate.Value)
            : (DateTime?)null;

        DateTime startDateVn = (lastSessionDateVn.HasValue && lastSessionDateVn.Value >= todayVn)
            ? lastSessionDateVn.Value.AddDays(1)
            : todayVn;

        var newSessions = new List<ClassSession>();
        var conflictsSkipped = new List<string>();

        for (var currentDateVn = startDateVn; currentDateVn <= targetEndDateVn; currentDateVn = currentDateVn.AddDays(1))
        {
            if ((int)currentDateVn.DayOfWeek == gymClass.DayOfWeek)
            {
                var sessionDateUtc = DateTime.SpecifyKind(currentDateVn.Date, DateTimeKind.Utc);
                var startAtUtc = DateTime.SpecifyKind(
                    currentDateVn.Date.Add(gymClass.StartTime).Subtract(SchedulingHelpers.VietnamOffset),
                    DateTimeKind.Utc);
                var endAtUtc = DateTime.SpecifyKind(
                    currentDateVn.Date.Add(gymClass.EndTime).Subtract(SchedulingHelpers.VietnamOffset),
                    DateTimeKind.Utc);

                if (startAtUtc <= nowUtc)
                    continue;

                if (await _sessionRepository.HasRoomConflictAsync(gymClass.BranchId, gymClass.Room, startAtUtc, endAtUtc, null, cancellationToken))
                {
                    conflictsSkipped.Add($"Ngày {currentDateVn:dd/MM/yyyy}: Trùng lịch phòng '{gymClass.Room}' tại chi nhánh.");
                    continue;
                }

                if (await _sessionRepository.HasTrainerConflictAsync(gymClass.TrainerId, startAtUtc, endAtUtc, null, cancellationToken))
                {
                    conflictsSkipped.Add($"Ngày {currentDateVn:dd/MM/yyyy}: Huấn luyện viên bị trùng lịch lớp khác hoặc khung PT.");
                    continue;
                }

                newSessions.Add(new ClassSession
                {
                    ClassId = gymClass.Id,
                    TrainerId = gymClass.TrainerId,
                    SessionDate = sessionDateUtc,
                    StartAt = startAtUtc,
                    EndAt = endAtUtc,
                    Status = "SCHEDULED"
                });
            }
        }

        if (newSessions.Any())
        {
            await _sessionRepository.AddRangeAsync(newSessions, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var mappedSessions = newSessions.Select(s => new SessionDto
        {
            Id = s.Id,
            ClassId = gymClass.Id,
            ClassName = gymClass.Name,
            BranchId = gymClass.BranchId,
            BranchName = gymClass.Branch?.Name ?? string.Empty,
            Room = gymClass.Room,
            TrainerId = s.TrainerId,
            TrainerName = gymClass.Trainer?.User?.FullName ?? string.Empty,
            SessionDate = SchedulingHelpers.Utc(s.SessionDate),
            StartAt = SchedulingHelpers.Utc(s.StartAt),
            EndAt = SchedulingHelpers.Utc(s.EndAt),
            Status = s.Status,
            Capacity = gymClass.Capacity,
            BookedCount = 0,
            WaitlistCount = 0
        }).ToList();

        return new GenerateSessionsResultDto
        {
            GeneratedCount = newSessions.Count,
            GeneratedUpTo = DateTime.SpecifyKind(targetEndDateVn, DateTimeKind.Utc),
            GeneratedSessions = mappedSessions,
            ConflictsSkipped = conflictsSkipped
        };
    }

    public async Task<IReadOnlyList<SessionDto>> GetClassSessionsAsync(Guid classId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var sessions = await _sessionRepository.GetByClassIdAsync(classId, fromDate, toDate, cancellationToken);
        return sessions.Select(MapToSessionDto).ToList();
    }

    public async Task<IReadOnlyList<SessionDto>> GetAllSessionsAsync(Guid? classId = null, Guid? branchId = null, Guid? trainerId = null, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var sessions = await _sessionRepository.GetAllSessionsAsync(classId, branchId, trainerId, fromDate, toDate, cancellationToken);
        return sessions.Select(MapToSessionDto).ToList();
    }

    public async Task<SessionDto> UpdateSessionAsync(Guid sessionId, UpdateSessionRequest request, CancellationToken cancellationToken = default)
    {
        var session = await _sessionRepository.GetByIdWithDetailsAsync(sessionId, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy buổi học với mã: {sessionId}");

        if (request.Cancel == true)
        {
            if (session.Status == "CANCELLED") return MapToSessionDto(session);

            session.Status = "CANCELLED";
            var activeBookings = session.Bookings
                .Where(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending)
                .ToList();
            foreach (var booking in activeBookings)
            {
                booking.Status = BookingStatus.AutoCancelled;
                booking.CancelledAt = DateTime.UtcNow;
            }

            var waitingEntries = session.WaitlistEntries.Where(w => w.Status == "WAITING").ToList();
            foreach (var entry in waitingEntries) entry.Status = "CANCELLED";

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var sessionStartVnStr = SchedulingHelpers.Utc(session.StartAt).Add(SchedulingHelpers.VietnamOffset).ToString("dd/MM/yyyy HH:mm");
            var trainerUserId = session.Trainer?.UserId;
            if (trainerUserId.HasValue)
            {
                var reasonText = !string.IsNullOrWhiteSpace(request.CancelReason) ? $". Lý do: {request.CancelReason}" : string.Empty;
                await _notificationService.SendNotificationAsync(
                    trainerUserId.Value,
                    "Buổi học đã bị hủy",
                    $"Buổi học lớp '{session.GymClass.Name}' vào ngày {sessionStartVnStr} đã bị hủy bởi quản trị viên{reasonText}.",
                    "WARNING",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }

            var bookedMemberUserIds = activeBookings.Select(b => b.Member?.UserId).Where(u => u.HasValue).Select(u => u!.Value).Distinct().ToList();
            if (bookedMemberUserIds.Any())
            {
                await _notificationService.SendBulkNotificationAsync(
                    bookedMemberUserIds,
                    "Buổi học đã bị hủy - Hoàn lượt tập",
                    $"Buổi học lớp '{session.GymClass.Name}' vào ngày {sessionStartVnStr} đã bị hủy. Lịch đặt của bạn đã được hủy và hoàn lại hạn mức tháng (nếu có).",
                    "INFO",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }

            var waitlistUserIds = waitingEntries.Select(w => w.Member?.UserId).Where(u => u.HasValue).Select(u => u!.Value).Distinct().ToList();
            if (waitlistUserIds.Any())
            {
                await _notificationService.SendBulkNotificationAsync(
                    waitlistUserIds,
                    "Lớp học trong danh sách chờ đã bị hủy",
                    $"Buổi học lớp '{session.GymClass.Name}' vào ngày {sessionStartVnStr} bạn đang chờ đã bị hủy bởi trung tâm.",
                    "INFO",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }

            return MapToSessionDto(session);
        }

        if (session.Status == "CANCELLED")
            throw new ValidationException("Không thể cập nhật thời gian hoặc huấn luyện viên cho buổi học đã bị hủy.");

        var newStart = request.StartAt ?? session.StartAt;
        var newEnd = request.EndAt ?? session.EndAt;
        var newTrainerId = request.TrainerId ?? session.TrainerId;

        if (newStart >= newEnd)
            throw new ValidationException("Thời gian bắt đầu buổi học phải trước thời gian kết thúc.");

        bool timeChanged = newStart != session.StartAt || newEnd != session.EndAt;
        bool trainerChanged = newTrainerId != session.TrainerId;

        if (!timeChanged && !trainerChanged)
            return MapToSessionDto(session);

        if (timeChanged && await _sessionRepository.HasRoomConflictAsync(session.GymClass.BranchId, session.GymClass.Room, newStart, newEnd, session.Id, cancellationToken))
            throw new ValidationException($"Phòng '{session.GymClass.Room}' đã có lớp học khác sử dụng trong khung giờ {newStart:HH:mm} - {newEnd:HH:mm}.");

        if (await _sessionRepository.HasTrainerConflictAsync(newTrainerId, newStart, newEnd, session.Id, cancellationToken))
            throw new ValidationException("Huấn luyện viên đã có lịch dạy lớp khác hoặc slot PT đã đặt trong khung giờ này.");

        Guid oldTrainerUserId = session.Trainer?.UserId ?? Guid.Empty;
        Guid? newTrainerUserId = null;
        string newTrainerName = string.Empty;

        if (trainerChanged)
        {
            var newTrainer = await _context.Trainers.Include(t => t.User).FirstOrDefaultAsync(t => t.Id == newTrainerId, cancellationToken)
                ?? throw new NotFoundException($"Không tìm thấy huấn luyện viên với mã: {newTrainerId}");

            newTrainerUserId = newTrainer.UserId;
            newTrainerName = newTrainer.User?.FullName ?? string.Empty;
            session.TrainerId = newTrainerId;
            session.Trainer = newTrainer;
        }

        if (timeChanged)
        {
            session.StartAt = newStart;
            session.EndAt = newEnd;
            session.SessionDate = newStart.Date;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var activeMemberUserIds = session.Bookings
            .Where(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending)
            .Select(b => b.Member?.UserId)
            .Where(u => u.HasValue)
            .Select(u => u!.Value)
            .Distinct()
            .ToList();

        var newStartVnStr = SchedulingHelpers.Utc(newStart).Add(SchedulingHelpers.VietnamOffset).ToString("dd/MM/yyyy HH:mm");
        var newEndTimeVnStr = SchedulingHelpers.Utc(newEnd).Add(SchedulingHelpers.VietnamOffset).ToString("HH:mm");
        var updatedStartVnStr = SchedulingHelpers.Utc(session.StartAt).Add(SchedulingHelpers.VietnamOffset).ToString("dd/MM/yyyy HH:mm");

        if (timeChanged)
        {
            if (session.Trainer?.UserId != null)
            {
                await _notificationService.SendNotificationAsync(
                    session.Trainer.UserId,
                    "Thay đổi lịch dạy lớp",
                    $"Buổi học lớp '{session.GymClass.Name}' đã đổi giờ sang: {newStartVnStr} - {newEndTimeVnStr}.",
                    "INFO",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }

            if (activeMemberUserIds.Any())
            {
                await _notificationService.SendBulkNotificationAsync(
                    activeMemberUserIds,
                    "Thay đổi lịch học",
                    $"Buổi học lớp '{session.GymClass.Name}' đã đổi giờ sang: {newStartVnStr} - {newEndTimeVnStr}.",
                    "INFO",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }
        }

        if (trainerChanged)
        {
            if (oldTrainerUserId != Guid.Empty)
            {
                await _notificationService.SendNotificationAsync(
                    oldTrainerUserId,
                    "Thay đổi lịch dạy",
                    $"Bạn đã được phân công người dạy thay cho buổi học lớp '{session.GymClass.Name}' vào ngày {updatedStartVnStr}.",
                    "INFO",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }

            if (newTrainerUserId.HasValue)
            {
                await _notificationService.SendNotificationAsync(
                    newTrainerUserId.Value,
                    "Phân công dạy thay buổi học",
                    $"Bạn được phân công dạy thay buổi học lớp '{session.GymClass.Name}' vào ngày {updatedStartVnStr}.",
                    "INFO",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }

            if (activeMemberUserIds.Any())
            {
                await _notificationService.SendBulkNotificationAsync(
                    activeMemberUserIds,
                    "Thay đổi huấn luyện viên",
                    $"Buổi học lớp '{session.GymClass.Name}' ngày {updatedStartVnStr} sẽ do HLV {newTrainerName} phụ trách giảng dạy.",
                    "INFO",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }
        }

        return MapToSessionDto(session);
    }

    // ================= PRIVATE HELPERS =================

    private async Task<List<(Guid UserId, string Title, string Content)>> CancelSessionInternalAsync(
        ClassSession session,
        string reason,
        CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;
        var startLocalText = SchedulingHelpers.Utc(session.StartAt)
            .Add(SchedulingHelpers.VietnamOffset)
            .ToString("HH:mm dd/MM/yyyy");

        var notifs = new List<(Guid UserId, string Title, string Content)>();

        session.Status = "CANCELLED";
        _classSessionRepository.Update(session);

        foreach (var booking in session.Bookings.Where(b => b.Status == BookingStatus.Confirmed))
        {
            booking.Status = BookingStatus.AutoCancelled;
            booking.CancelledAt = nowUtc;
            _bookingRepository.Update(booking);

            const string title = "Buổi học bị hủy — Đã hoàn lượt";
            var content = $"Lớp {session.GymClass.Name} lúc {startLocalText} đã bị hủy ({reason}). Lượt đặt của bạn đã được hoàn lại.";
            await _notificationRepository.AddAsync(
                SchedulingHelpers.BuildNotification(booking.Member.UserId, "SESSION_CANCELLED", title, content, "ClassSession", session.Id),
                cancellationToken);
            notifs.Add((booking.Member.UserId, title, content));
        }

        foreach (var entry in session.WaitlistEntries.Where(w => w.Status.Equals("WAITING", StringComparison.OrdinalIgnoreCase)))
        {
            entry.Status = "CANCELLED";
            _waitlistEntryRepository.Update(entry);

            const string title = "Buổi học trong danh sách chờ đã hủy";
            var content = $"Lớp {session.GymClass.Name} lúc {startLocalText} đã bị hủy ({reason}).";
            await _notificationRepository.AddAsync(
                SchedulingHelpers.BuildNotification(entry.Member.UserId, "SESSION_CANCELLED", title, content, "ClassSession", session.Id),
                cancellationToken);
            notifs.Add((entry.Member.UserId, title, content));
        }

        const string trainerTitle = "Buổi dạy bị hủy";
        var trainerContent = $"Buổi dạy lớp {session.GymClass.Name} lúc {startLocalText} đã bị hủy ({reason}).";
        await _notificationRepository.AddAsync(
            SchedulingHelpers.BuildNotification(session.Trainer.UserId, "SESSION_CANCELLED", trainerTitle, trainerContent, "ClassSession", session.Id),
            cancellationToken);
        notifs.Add((session.Trainer.UserId, trainerTitle, trainerContent));

        return notifs;
    }

    private async Task<Trainer> ResolveTrainerAsync(Guid trainerOrUserId, CancellationToken cancellationToken)
    {
        var trainer = await _trainerRepository.GetWithDetailsAsync(trainerOrUserId, cancellationToken)
            ?? await _trainerRepository.GetByUserIdAsync(trainerOrUserId, cancellationToken);

        return trainer ?? throw new NotFoundException($"Không tìm thấy Huấn luyện viên với mã: {trainerOrUserId}");
    }

    private static void ValidateTrainerBelongsToBranch(Trainer trainer, Guid branchId, string branchName)
    {
        if (trainer.BranchId != branchId)
        {
            var trainerLabel = string.IsNullOrWhiteSpace(trainer.User?.FullName)
                ? trainer.Id.ToString()
                : trainer.User.FullName;
            throw new ValidationException(
                $"Huấn luyện viên '{trainerLabel}' không thuộc chi nhánh '{branchName}'. Vui lòng chọn HLV của chi nhánh này.");
        }
    }

    private static TimeSpan ResolveEndTime(TimeSpan startTime, string? endTimeStr, int? durationMinutes)
    {
        TimeSpan endTime;
        if (!string.IsNullOrWhiteSpace(endTimeStr))
        {
            endTime = SchedulingHelpers.ParseTimeSpan(endTimeStr, "Giờ kết thúc");
        }
        else
        {
            var mins = durationMinutes ?? 60;
            if (mins < 15)
                throw new ValidationException("Thời lượng lớp học tối thiểu là 15 phút.");
            endTime = startTime.Add(TimeSpan.FromMinutes(mins));
        }

        if (endTime <= startTime || endTime >= TimeSpan.FromHours(24))
            throw new ValidationException("Giờ kết thúc phải sau giờ bắt đầu và nằm trong cùng ngày.");

        return endTime;
    }

    private async Task ValidateClassScheduleConflictsAsync(
        Guid branchId,
        Guid trainerId,
        string room,
        IReadOnlyList<int> days,
        TimeSpan startTime,
        TimeSpan endTime,
        Guid? excludeClassId,
        CancellationToken cancellationToken)
    {
        foreach (var day in days)
        {
            if (await _classRepository.HasRoomConflictAsync(branchId, room, day, startTime, endTime, excludeClassId, cancellationToken))
                throw new ValidationException($"Phòng '{room}' bị trùng lịch với lớp khác trong khung giờ {startTime:hh\\:mm}–{endTime:hh\\:mm}.");

            if (await _classRepository.HasTrainerClassConflictAsync(trainerId, day, startTime, endTime, excludeClassId, cancellationToken))
                throw new ValidationException($"Huấn luyện viên đã có lớp dạy khác trùng khung giờ {startTime:hh\\:mm}–{endTime:hh\\:mm}.");
        }
    }

    private async Task<List<ClassSession>> BuildNonConflictingSessionsAsync(
        GymClass gymClass,
        Guid trainerId,
        Guid branchId,
        string room,
        IReadOnlyList<int> days,
        int weeks,
        CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;
        var todayVn = nowUtc.Add(SchedulingHelpers.VietnamOffset).Date;
        var totalDays = weeks * 7;

        var existingStartAts = gymClass.Sessions
            .Where(s => !s.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase))
            .Select(s => SchedulingHelpers.Utc(s.StartAt))
            .ToHashSet();

        var created = new List<ClassSession>();

        for (int offset = 0; offset <= totalDays; offset++)
        {
            var dateVn = todayVn.AddDays(offset);
            if (!days.Contains((int)dateVn.DayOfWeek))
                continue;

            var startUtc = dateVn.Add(gymClass.StartTime).Subtract(SchedulingHelpers.VietnamOffset);
            var endUtc = dateVn.Add(gymClass.EndTime).Subtract(SchedulingHelpers.VietnamOffset);

            if (startUtc <= nowUtc || existingStartAts.Contains(startUtc))
                continue;

            if (await _classSessionRepository.HasRoomConflictAsync(branchId, room, startUtc, endUtc, null, cancellationToken))
                throw new ValidationException($"Phòng '{room}' bị trùng lịch vào ngày {dateVn:dd/MM/yyyy} ({gymClass.StartTime:hh\\:mm}–{gymClass.EndTime:hh\\:mm}).");

            if (await _classSessionRepository.HasTrainerSessionConflictAsync(trainerId, startUtc, endUtc, null, cancellationToken))
                throw new ValidationException($"Huấn luyện viên bị trùng buổi dạy vào ngày {dateVn:dd/MM/yyyy} ({gymClass.StartTime:hh\\:mm}–{gymClass.EndTime:hh\\:mm}).");

            if (await HasBookedPtConflictAsync(trainerId, startUtc, endUtc, cancellationToken))
                throw new ValidationException($"Huấn luyện viên đã có lịch hẹn PT 1-kèm-1 vào ngày {dateVn:dd/MM/yyyy} ({gymClass.StartTime:hh\\:mm}–{gymClass.EndTime:hh\\:mm}).");

            created.Add(new ClassSession
            {
                ClassId = gymClass.Id,
                TrainerId = trainerId,
                SessionDate = dateVn,
                StartAt = startUtc,
                EndAt = endUtc,
                Status = "SCHEDULED"
            });
        }

        return created;
    }

    private async Task<bool> HasBookedPtConflictAsync(
        Guid trainerId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        var slots = await _trainerAvailabilityRepository.GetByTrainerIdAsync(trainerId, cancellationToken);
        return slots.Any(a =>
            !a.IsDeleted &&
            SchedulingHelpers.Utc(a.StartAt) < endUtc &&
            startUtc < SchedulingHelpers.Utc(a.EndAt));
    }

    private static void ValidateClassTime(TimeSpan startTime, TimeSpan endTime)
    {
        if (startTime >= endTime)
            throw new ValidationException("Giờ bắt đầu phải trước giờ kết thúc.");
    }

    private static ClassDto MapToClassDto(GymClass c) => new()
    {
        Id = c.Id,
        BranchId = c.BranchId,
        BranchName = c.Branch?.Name ?? string.Empty,
        TrainerId = c.TrainerId,
        TrainerName = c.Trainer?.User?.FullName ?? string.Empty,
        Name = c.Name,
        Room = c.Room,
        Capacity = c.Capacity,
        DayOfWeek = c.DayOfWeek,
        StartTime = c.StartTime,
        EndTime = c.EndTime,
        TotalSessionsCount = c.Sessions?.Count ?? 0
    };

    private static SessionDto MapToSessionDto(ClassSession s) => new()
    {
        Id = s.Id,
        ClassId = s.ClassId,
        ClassName = s.GymClass?.Name ?? string.Empty,
        BranchId = s.GymClass?.BranchId ?? Guid.Empty,
        BranchName = s.GymClass?.Branch?.Name ?? string.Empty,
        Room = s.GymClass?.Room ?? string.Empty,
        TrainerId = s.TrainerId,
        TrainerName = s.Trainer?.User?.FullName ?? string.Empty,
        SessionDate = SchedulingHelpers.Utc(s.SessionDate),
        StartAt = SchedulingHelpers.Utc(s.StartAt),
        EndAt = SchedulingHelpers.Utc(s.EndAt),
        Status = s.Status,
        Capacity = s.GymClass?.Capacity ?? 0,
        BookedCount = s.Bookings?.Count(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending || b.Status == BookingStatus.Attended) ?? 0,
        WaitlistCount = s.WaitlistEntries?.Count(w => w.Status == "WAITING") ?? 0
    };

    private static GymClassDetailDto MapClassDetailDto(GymClass c)
    {
        var nowUtc = DateTime.UtcNow;
        var (category, color) = SchedulingHelpers.InferCategoryAndColor(c.Name, c.Room);
        var duration = Math.Max(15, (int)Math.Round((c.EndTime - c.StartTime).TotalMinutes));

        var upcomingSessions = c.Sessions?
            .Where(s =>
                SchedulingHelpers.Utc(s.StartAt) > nowUtc &&
                !s.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase))
            .ToList() ?? new List<ClassSession>();

        var daysOfWeek = (c.Sessions ?? Array.Empty<ClassSession>())
            .Where(s => !s.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase))
            .Select(s => (int)s.SessionDate.DayOfWeek)
            .Append(c.DayOfWeek == 7 ? 0 : c.DayOfWeek)
            .Distinct()
            .OrderBy(d => d)
            .ToList();

        var reviews = c.Reviews?.ToList() ?? new List<Review>();
        var avgRating = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.Rating), 1) : 5.0;

        var hasAnySessions = c.Sessions != null && c.Sessions.Count > 0;
        var hasOnlyCancelledFuture = hasAnySessions &&
            c.Sessions!.All(s => s.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase));

        return new GymClassDetailDto
        {
            Id = c.Id,
            BranchId = c.BranchId,
            BranchName = c.Branch?.Name ?? string.Empty,
            TrainerId = c.TrainerId,
            TrainerUserId = c.Trainer?.UserId ?? Guid.Empty,
            TrainerName = c.Trainer?.User?.FullName ?? "Chưa phân công",
            TrainerSpecialty = c.Trainer?.Specialty,
            Name = c.Name,
            Room = c.Room,
            Capacity = c.Capacity,
            DayOfWeek = c.DayOfWeek == 7 ? 0 : c.DayOfWeek,
            DaysOfWeek = daysOfWeek,
            StartTime = c.StartTime.ToString(@"hh\:mm"),
            EndTime = c.EndTime.ToString(@"hh\:mm"),
            DurationMinutes = duration,
            Category = category,
            Color = color,
            UpcomingSessionCount = upcomingSessions.Count,
            Active = c.IsActive && !hasOnlyCancelledFuture,
            AverageRating = avgRating,
            ReviewCount = reviews.Count
        };
    }

    private static ClassSessionDto MapSessionDto(ClassSession s, Guid? currentMemberId, int waitlistCutoffHours = 8)
    {
        var nowUtc = DateTime.UtcNow;
        var gc = s.GymClass;
        var (category, color) = SchedulingHelpers.InferCategoryAndColor(gc.Name, gc.Room);

        var startAt = SchedulingHelpers.Utc(s.StartAt);
        var endAt = SchedulingHelpers.Utc(s.EndAt);
        var duration = Math.Max(15, (int)Math.Round((endAt - startAt).TotalMinutes));

        var activeSeatBookings = s.Bookings?
            .Where(b =>
                b.Status == BookingStatus.Confirmed ||
                b.Status == BookingStatus.Attended)
            .ToList() ?? new List<Booking>();

        var bookedCount = activeSeatBookings.Count;
        var attendedCount = activeSeatBookings.Count(b => b.Status == BookingStatus.Attended);
        var availableSlots = Math.Max(0, gc.Capacity - bookedCount);

        var waitingEntries = s.WaitlistEntries?
            .Where(w => w.Status.Equals("WAITING", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(w => w.PriorityLevel)
            .ThenBy(w => w.RegisteredAt)
            .ToList() ?? new List<WaitlistEntry>();

        var hoursUntilStart = (startAt - nowUtc).TotalHours;
        var isCancelled = s.Status.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase);
        var isCompleted = s.Status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase);
        var expiredStandbyCount = (!isCancelled && hoursUntilStart <= 0.5)
            ? (s.WaitlistEntries?.Count(w => w.Status.Equals("EXPIRED", StringComparison.OrdinalIgnoreCase)) ?? 0)
            : 0;
        var displayWaitlistCount = waitingEntries.Count + expiredStandbyCount;

        var canJoinWaitlist = !isCancelled && !isCompleted && bookedCount >= gc.Capacity && hoursUntilStart > waitlistCutoffHours;

        var reviews = gc.Reviews?.ToList() ?? new List<Review>();
        var avgRating = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.Rating), 1) : 5.0;

        Booking? myBooking = null;
        WaitlistEntry? myWaitlist = null;
        int? myWaitlistPos = null;

        if (currentMemberId.HasValue)
        {
            myBooking = s.Bookings?.FirstOrDefault(b =>
                b.MemberId == currentMemberId.Value &&
                (b.Status == BookingStatus.Confirmed ||
                 b.Status == BookingStatus.Attended ||
                 b.Status == BookingStatus.NoShow));
            myWaitlist = waitingEntries.FirstOrDefault(w => w.MemberId == currentMemberId.Value);
            if (myWaitlist != null)
            {
                var idx = waitingEntries.FindIndex(w => w.Id == myWaitlist.Id);
                myWaitlistPos = idx >= 0 ? idx + 1 : null;
            }
        }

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
            WaitlistCount = displayWaitlistCount,
            AttendanceConfirmed = isCompleted,
            AttendedCount = attendedCount,
            CanJoinWaitlist = canJoinWaitlist,
            HoursUntilStart = Math.Round(hoursUntilStart, 2),
            AverageRating = avgRating,
            ReviewCount = reviews.Count,
            MyBookingId = myBooking?.Id,
            MyBookingStatus = myBooking?.Status.ToString(),
            MyWaitlistEntryId = myWaitlist?.Id,
            MyWaitlistPosition = myWaitlistPos
        };
    }
}
