using DFGymCenter.Application.Common.Interfaces;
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
    private readonly ISessionRepository _sessionRepository;
    private readonly INotificationService _notificationService;
    private readonly IAppDbContext _context;
    private readonly IUnitOfWork _unitOfWork;

    public GymClassService(
        IGymClassRepository classRepository,
        ISessionRepository sessionRepository,
        INotificationService notificationService,
        IAppDbContext context,
        IUnitOfWork unitOfWork)
    {
        _classRepository = classRepository;
        _sessionRepository = sessionRepository;
        _notificationService = notificationService;
        _context = context;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<ClassDto>> GetAllClassesAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        var classes = await _classRepository.GetAllWithDetailsAsync(branchId, cancellationToken);
        return classes.Select(MapToClassDto).ToList();
    }

    public async Task<ClassDto> GetClassByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var gymClass = await _classRepository.GetByIdWithDetailsAsync(id, cancellationToken);
        if (gymClass == null)
        {
            throw new NotFoundException($"Không tìm thấy lớp học với mã: {id}");
        }

        return MapToClassDto(gymClass);
    }

    public async Task<ClassDto> CreateClassAsync(CreateClassRequest request, CancellationToken cancellationToken = default)
    {
        ValidateClassTime(request.StartTime, request.EndTime);

        if (request.Capacity <= 0)
        {
            throw new ValidationException("Sức chứa lớp học phải lớn hơn 0.");
        }

        if (request.DayOfWeek < 0 || request.DayOfWeek > 6)
        {
            throw new ValidationException("Thứ trong tuần không hợp lệ (0 = Chủ nhật, 1 = Thứ hai, ..., 6 = Thứ bảy).");
        }

        var branchExists = await _context.Branches.AnyAsync(b => b.Id == request.BranchId, cancellationToken);
        if (!branchExists)
        {
            throw new NotFoundException($"Không tìm thấy chi nhánh với mã: {request.BranchId}");
        }

        var trainerExists = await _context.Trainers.AnyAsync(t => t.Id == request.TrainerId, cancellationToken);
        if (!trainerExists)
        {
            throw new NotFoundException($"Không tìm thấy huấn luyện viên với mã: {request.TrainerId}");
        }

        var gymClass = new GymClass
        {
            BranchId = request.BranchId,
            TrainerId = request.TrainerId,
            Name = request.Name.Trim(),
            Room = request.Room.Trim(),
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
        var gymClass = await _classRepository.GetByIdWithDetailsAsync(id, cancellationToken);
        if (gymClass == null)
        {
            throw new NotFoundException($"Không tìm thấy lớp học với mã: {id}");
        }

        var newStartTime = request.StartTime ?? gymClass.StartTime;
        var newEndTime = request.EndTime ?? gymClass.EndTime;
        ValidateClassTime(newStartTime, newEndTime);

        if (request.Capacity.HasValue && request.Capacity.Value <= 0)
        {
            throw new ValidationException("Sức chứa lớp học phải lớn hơn 0.");
        }

        if (request.DayOfWeek.HasValue && (request.DayOfWeek.Value < 0 || request.DayOfWeek.Value > 6))
        {
            throw new ValidationException("Thứ trong tuần không hợp lệ (0 = Chủ nhật, 1 = Thứ hai, ..., 6 = Thứ bảy).");
        }

        if (request.BranchId.HasValue && request.BranchId.Value != gymClass.BranchId)
        {
            var branchExists = await _context.Branches.AnyAsync(b => b.Id == request.BranchId.Value, cancellationToken);
            if (!branchExists)
            {
                throw new NotFoundException($"Không tìm thấy chi nhánh với mã: {request.BranchId.Value}");
            }
            gymClass.BranchId = request.BranchId.Value;
        }

        if (request.TrainerId.HasValue && request.TrainerId.Value != gymClass.TrainerId)
        {
            var trainerExists = await _context.Trainers.AnyAsync(t => t.Id == request.TrainerId.Value, cancellationToken);
            if (!trainerExists)
            {
                throw new NotFoundException($"Không tìm thấy huấn luyện viên với mã: {request.TrainerId.Value}");
            }
            gymClass.TrainerId = request.TrainerId.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            gymClass.Name = request.Name.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request.Room))
        {
            gymClass.Room = request.Room.Trim();
        }

        if (request.Capacity.HasValue)
        {
            gymClass.Capacity = request.Capacity.Value;
        }

        if (request.DayOfWeek.HasValue)
        {
            gymClass.DayOfWeek = request.DayOfWeek.Value;
        }

        gymClass.StartTime = newStartTime;
        gymClass.EndTime = newEndTime;

        // Lưu ý: Sửa lớp CHỈ áp dụng cho các buổi sinh sau, không sửa đổi các buổi đã sinh trước đó
        _classRepository.Update(gymClass);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetClassByIdAsync(gymClass.Id, cancellationToken);
    }

    public async Task<GenerateSessionsResultDto> GenerateSessionsAsync(Guid classId, CancellationToken cancellationToken = default)
    {
        var gymClass = await _classRepository.GetByIdWithDetailsAsync(classId, cancellationToken);
        if (gymClass == null)
        {
            throw new NotFoundException($"Không tìm thấy lớp học với mã: {classId}");
        }

        // Đọc cấu hình CLASS_GENERATE_WEEKS_AHEAD từ bảng SystemSettings
        int weeksAhead = 4; // Mặc định 4 tuần
        var setting = await _context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SettingKey == "CLASS_GENERATE_WEEKS_AHEAD", cancellationToken);

        if (setting != null && int.TryParse(setting.SettingValue, out int parsedWeeks) && parsedWeeks > 0)
        {
            weeksAhead = parsedWeeks;
        }

        var today = DateTime.Today;
        var targetEndDate = today.AddDays(weeksAhead * 7);

        // Lấy ngày buổi học mới nhất đã từng sinh của lớp này
        var lastSessionDate = await _sessionRepository.GetLastSessionDateAsync(classId, cancellationToken);

        DateTime startDate;
        if (lastSessionDate.HasValue && lastSessionDate.Value.Date >= today)
        {
            startDate = lastSessionDate.Value.Date.AddDays(1);
        }
        else
        {
            startDate = today;
        }

        var newSessions = new List<ClassSession>();
        var conflictsSkipped = new List<string>();

        for (var currentDate = startDate; currentDate <= targetEndDate; currentDate = currentDate.AddDays(1))
        {
            // Kiểm tra ngày trong tuần khớp với lịch lớp
            if ((int)currentDate.DayOfWeek == gymClass.DayOfWeek)
            {
                var sessionDate = currentDate.Date;
                var startAt = sessionDate.Add(gymClass.StartTime);
                var endAt = sessionDate.Add(gymClass.EndTime);

                // 1. Kiểm tra trùng phòng tại chi nhánh
                bool roomConflict = await _sessionRepository.HasRoomConflictAsync(
                    gymClass.BranchId,
                    gymClass.Room,
                    startAt,
                    endAt,
                    null,
                    cancellationToken);

                if (roomConflict)
                {
                    conflictsSkipped.Add($"Ngày {sessionDate:dd/MM/yyyy}: Trùng lịch phòng '{gymClass.Room}' tại chi nhánh.");
                    continue;
                }

                // 2. Kiểm tra trùng lịch HLV (cả buổi lớp và slot PT đã đặt)
                bool trainerConflict = await _sessionRepository.HasTrainerConflictAsync(
                    gymClass.TrainerId,
                    startAt,
                    endAt,
                    null,
                    cancellationToken);

                if (trainerConflict)
                {
                    conflictsSkipped.Add($"Ngày {sessionDate:dd/MM/yyyy}: Huấn luyện viên bị trùng lịch lớp khác hoặc slot PT đã đặt.");
                    continue;
                }

                var session = new ClassSession
                {
                    ClassId = gymClass.Id,
                    TrainerId = gymClass.TrainerId,
                    SessionDate = sessionDate,
                    StartAt = startAt,
                    EndAt = endAt,
                    Status = "SCHEDULED"
                };

                newSessions.Add(session);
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
            SessionDate = s.SessionDate,
            StartAt = s.StartAt,
            EndAt = s.EndAt,
            Status = s.Status,
            Capacity = gymClass.Capacity,
            BookedCount = 0,
            WaitlistCount = 0
        }).ToList();

        return new GenerateSessionsResultDto
        {
            GeneratedCount = newSessions.Count,
            GeneratedUpTo = targetEndDate,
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
        var session = await _sessionRepository.GetByIdWithDetailsAsync(sessionId, cancellationToken);
        if (session == null)
        {
            throw new NotFoundException($"Không tìm thấy buổi học với mã: {sessionId}");
        }

        // Trường hợp 1: HỦY BUỔI HỌC
        if (request.Cancel == true)
        {
            if (session.Status == "CANCELLED")
            {
                return MapToSessionDto(session);
            }

            session.Status = "CANCELLED";

            // Huỷ toàn bộ Bookings của buổi học và hoàn lượt tập
            var activeBookings = session.Bookings
                .Where(b => b.Status != BookingStatus.Cancelled)
                .ToList();

            foreach (var booking in activeBookings)
            {
                booking.Status = BookingStatus.Cancelled;
                booking.CancelledAt = DateTime.UtcNow;

                // Hoàn lại lượt tập cho thẻ hội viên
                if (booking.Membership != null)
                {
                    booking.Membership.RemainingSessions += 1;
                }
            }

            // Đóng toàn bộ Waitlist của buổi học
            var waitingEntries = session.WaitlistEntries
                .Where(w => w.Status == "WAITING")
                .ToList();

            foreach (var entry in waitingEntries)
            {
                entry.Status = "CANCELLED";
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // Gửi thông báo cho Huấn luyện viên
            var trainerUserId = session.Trainer?.UserId;
            if (trainerUserId.HasValue)
            {
                var reasonText = !string.IsNullOrWhiteSpace(request.CancelReason) ? $". Lý do: {request.CancelReason}" : string.Empty;
                await _notificationService.SendNotificationAsync(
                    trainerUserId.Value,
                    "Buổi học đã bị hủy",
                    $"Buổi học lớp '{session.GymClass.Name}' vào ngày {session.StartAt:dd/MM/yyyy HH:mm} đã bị hủy bởi quản trị viên{reasonText}.",
                    "WARNING",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }

            // Gửi thông báo cho toàn bộ Hội viên đã đặt chỗ (kèm thông tin hoàn lượt)
            var bookedMemberUserIds = activeBookings
                .Select(b => b.Member?.UserId)
                .Where(u => u.HasValue)
                .Select(u => u!.Value)
                .Distinct()
                .ToList();

            if (bookedMemberUserIds.Any())
            {
                await _notificationService.SendBulkNotificationAsync(
                    bookedMemberUserIds,
                    "Buổi học đã bị hủy - Hoàn lượt tập",
                    $"Buổi học lớp '{session.GymClass.Name}' vào ngày {session.StartAt:dd/MM/yyyy HH:mm} đã bị hủy. Lượt học của bạn đã được hoàn lại vào gói tập.",
                    "INFO",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }

            // Gửi thông báo cho hội viên trong danh sách chờ
            var waitlistUserIds = waitingEntries
                .Select(w => w.Member?.UserId)
                .Where(u => u.HasValue)
                .Select(u => u!.Value)
                .Distinct()
                .ToList();

            if (waitlistUserIds.Any())
            {
                await _notificationService.SendBulkNotificationAsync(
                    waitlistUserIds,
                    "Lớp học trong danh sách chờ đã bị hủy",
                    $"Buổi học lớp '{session.GymClass.Name}' vào ngày {session.StartAt:dd/MM/yyyy HH:mm} bạn đang chờ đã bị hủy bởi trung tâm.",
                    "INFO",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }

            return MapToSessionDto(session);
        }

        // Trường hợp 2: ĐỔI GIỜ HOẶC ĐỔI HLV DẠY THAY
        if (session.Status == "CANCELLED")
        {
            throw new ValidationException("Không thể cập nhật thời gian hoặc huấn luyện viên cho buổi học đã bị hủy.");
        }

        var newStart = request.StartAt ?? session.StartAt;
        var newEnd = request.EndAt ?? session.EndAt;
        var newTrainerId = request.TrainerId ?? session.TrainerId;

        if (newStart >= newEnd)
        {
            throw new ValidationException("Thời gian bắt đầu buổi học phải trước thời gian kết thúc.");
        }

        bool timeChanged = newStart != session.StartAt || newEnd != session.EndAt;
        bool trainerChanged = newTrainerId != session.TrainerId;

        if (!timeChanged && !trainerChanged)
        {
            return MapToSessionDto(session);
        }

        // Kiểm tra trùng phòng nếu thời gian thay đổi
        if (timeChanged)
        {
            bool roomConflict = await _sessionRepository.HasRoomConflictAsync(
                session.GymClass.BranchId,
                session.GymClass.Room,
                newStart,
                newEnd,
                session.Id,
                cancellationToken);

            if (roomConflict)
            {
                throw new ValidationException($"Phòng '{session.GymClass.Room}' đã có lớp học khác sử dụng trong khung giờ {newStart:HH:mm} - {newEnd:HH:mm}.");
            }
        }

        // Kiểm tra trùng lịch HLV mới (cả buổi lớp và slot PT đã đặt)
        bool trainerConflict = await _sessionRepository.HasTrainerConflictAsync(
            newTrainerId,
            newStart,
            newEnd,
            session.Id,
            cancellationToken);

        if (trainerConflict)
        {
            throw new ValidationException("Huấn luyện viên đã có lịch dạy lớp khác hoặc slot PT đã đặt trong khung giờ này.");
        }

        Guid oldTrainerUserId = session.Trainer?.UserId ?? Guid.Empty;
        Guid? newTrainerUserId = null;
        string newTrainerName = string.Empty;

        if (trainerChanged)
        {
            var newTrainer = await _context.Trainers
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.Id == newTrainerId, cancellationToken);

            if (newTrainer == null)
            {
                throw new NotFoundException($"Không tìm thấy huấn luyện viên với mã: {newTrainerId}");
            }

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

        // Lấy danh sách hội viên đã đặt chỗ để thông báo
        var activeMemberUserIds = session.Bookings
            .Where(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending)
            .Select(b => b.Member?.UserId)
            .Where(u => u.HasValue)
            .Select(u => u!.Value)
            .Distinct()
            .ToList();

        // 1. Thông báo đổi giờ
        if (timeChanged)
        {
            if (session.Trainer?.UserId != null)
            {
                await _notificationService.SendNotificationAsync(
                    session.Trainer.UserId,
                    "Thay đổi lịch dạy lớp",
                    $"Buổi học lớp '{session.GymClass.Name}' đã đổi giờ sang: {newStart:dd/MM/yyyy HH:mm} - {newEnd:HH:mm}.",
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
                    $"Buổi học lớp '{session.GymClass.Name}' đã đổi giờ sang: {newStart:dd/MM/yyyy HH:mm} - {newEnd:HH:mm}.",
                    "INFO",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }
        }

        // 2. Thông báo đổi HLV dạy thay
        if (trainerChanged)
        {
            if (oldTrainerUserId != Guid.Empty)
            {
                await _notificationService.SendNotificationAsync(
                    oldTrainerUserId,
                    "Thay đổi lịch dạy",
                    $"Bạn đã được phân công người dạy thay cho buổi học lớp '{session.GymClass.Name}' vào ngày {session.StartAt:dd/MM/yyyy HH:mm}.",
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
                    $"Bạn được phân công dạy thay buổi học lớp '{session.GymClass.Name}' vào ngày {session.StartAt:dd/MM/yyyy HH:mm}.",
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
                    $"Buổi học lớp '{session.GymClass.Name}' ngày {session.StartAt:dd/MM/yyyy HH:mm} sẽ do HLV {newTrainerName} phụ trách giảng dạy.",
                    "INFO",
                    "ClassSession",
                    session.Id,
                    cancellationToken);
            }
        }

        return MapToSessionDto(session);
    }

    private static void ValidateClassTime(TimeSpan startTime, TimeSpan endTime)
    {
        if (startTime >= endTime)
        {
            throw new ValidationException("Giờ bắt đầu phải trước giờ kết thúc.");
        }
    }

    private static ClassDto MapToClassDto(GymClass c)
    {
        return new ClassDto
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
    }

    private static SessionDto MapToSessionDto(ClassSession s)
    {
        return new SessionDto
        {
            Id = s.Id,
            ClassId = s.ClassId,
            ClassName = s.GymClass?.Name ?? string.Empty,
            BranchId = s.GymClass?.BranchId ?? Guid.Empty,
            BranchName = s.GymClass?.Branch?.Name ?? string.Empty,
            Room = s.GymClass?.Room ?? string.Empty,
            TrainerId = s.TrainerId,
            TrainerName = s.Trainer?.User?.FullName ?? string.Empty,
            SessionDate = s.SessionDate,
            StartAt = s.StartAt,
            EndAt = s.EndAt,
            Status = s.Status,
            Capacity = s.GymClass?.Capacity ?? 0,
            BookedCount = s.Bookings?.Count(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending) ?? 0,
            WaitlistCount = s.WaitlistEntries?.Count(w => w.Status == "WAITING") ?? 0
        };
    }
}
