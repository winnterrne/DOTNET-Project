using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using INotificationService = DFGymCenter.Application.Common.Interfaces.INotificationService;

namespace DFGymCenter.Application.Services.Implementations;

public class BackgroundJobService : IBackgroundJobService
{
    private const int DefaultWaitlistCutoffHours = 8;
    private const int DefaultReminderBeforeHours = 2;

    private readonly IAppDbContext _context;
    private readonly INotificationService _notificationService;
    private readonly IGymClassService _gymClassService;
    private readonly ILogger<BackgroundJobService> _logger;

    public BackgroundJobService(
        IAppDbContext context,
        INotificationService notificationService,
        IGymClassService gymClassService,
        ILogger<BackgroundJobService> logger)
    {
        _context = context;
        _notificationService = notificationService;
        _gymClassService = gymClassService;
        _logger = logger;
    }

    public async Task<int> ProcessWaitlistCutoffAsync(CancellationToken cancellationToken = default)
    {
        int cutoffHours = await GetIntSettingAsync("WAITLIST_CUTOFF_HOURS", DefaultWaitlistCutoffHours, cancellationToken);
        var now = DateTime.UtcNow;
        var cutoffLimit = now.AddHours(cutoffHours);

        var waitingEntries = await _context.WaitlistEntries
            .Include(w => w.Member)
            .Include(w => w.ClassSession)
                .ThenInclude(cs => cs.GymClass)
            .Where(w => w.Status == "WAITING"
                && w.ClassSession.Status != "CANCELLED"
                && w.ClassSession.StartAt > now
                && w.ClassSession.StartAt <= cutoffLimit)
            .ToListAsync(cancellationToken);

        if (waitingEntries.Count == 0)
        {
            return 0;
        }

        foreach (var entry in waitingEntries)
        {
            entry.Status = "EXPIRED";
        }

        await _context.SaveChangesAsync(cancellationToken);

        foreach (var entry in waitingEntries)
        {
            if (entry.Member == null) continue;

            var className = entry.ClassSession?.GymClass?.Name ?? "Lớp học";
            var startAtText = entry.ClassSession != null
                ? SchedulingHelpers.Utc(entry.ClassSession.StartAt).Add(SchedulingHelpers.VietnamOffset).ToString("dd/MM/yyyy HH:mm")
                : string.Empty;

            await _notificationService.SendNotificationAsync(
                entry.Member.UserId,
                "Hết hạn danh sách chờ - Lớp đã đầy",
                $"Lớp '{className}' lúc {startAtText} đã đủ sĩ số và sắp diễn ra. Rất tiếc danh sách chờ của bạn đã hết hạn.",
                "WAITLIST_EXPIRED",
                "WaitlistEntry",
                entry.Id,
                cancellationToken);
        }

        _logger.LogInformation("WaitlistCutoffJob: Đã chuyển {Count} mục waitlist sang EXPIRED (cutoff: {Hours}h).", waitingEntries.Count, cutoffHours);
        return waitingEntries.Count;
    }

    public async Task<int> ProcessBookingRemindersAsync(CancellationToken cancellationToken = default)
    {
        int reminderHours = await GetIntSettingAsync("REMINDER_BEFORE_HOURS", DefaultReminderBeforeHours, cancellationToken);
        var now = DateTime.UtcNow;
        var reminderLimit = now.AddHours(reminderHours);

        var upcomingBookings = await _context.Bookings
            .AsNoTracking()
            .Include(b => b.Member)
                .ThenInclude(m => m.User)
            .Include(b => b.ClassSession)
                .ThenInclude(cs => cs!.GymClass)
                    .ThenInclude(gc => gc.Branch)
            .Include(b => b.ClassSession)
                .ThenInclude(cs => cs!.Trainer)
            .Include(b => b.Availability)
                .ThenInclude(a => a!.Trainer)
            .Where(b => b.Status == BookingStatus.Confirmed && (
                (b.Type == BookingType.Class
                    && b.ClassSession != null
                    && b.ClassSession.Status != "CANCELLED"
                    && b.ClassSession.StartAt > now
                    && b.ClassSession.StartAt <= reminderLimit)
                ||
                (b.Type == BookingType.PersonalTrainer
                    && b.Availability != null
                    && b.Availability.StartAt > now
                    && b.Availability.StartAt <= reminderLimit)
            ))
            .ToListAsync(cancellationToken);

        if (upcomingBookings.Count == 0)
        {
            return 0;
        }

        var bookingIds = upcomingBookings.Select(b => b.Id).ToList();
        var classSessionIds = upcomingBookings
            .Where(b => b.ClassSessionId.HasValue)
            .Select(b => b.ClassSessionId!.Value)
            .Distinct()
            .ToList();

        var sentMemberBookingIds = await _context.Notifications
            .AsNoTracking()
            .Where(n => n.RefType == "BookingReminder" && n.RefId.HasValue && bookingIds.Contains(n.RefId.Value))
            .Select(n => n.RefId!.Value)
            .ToHashSetAsync(cancellationToken);

        var sentTrainerPtBookingIds = await _context.Notifications
            .AsNoTracking()
            .Where(n => n.RefType == "TrainerBookingReminder" && n.RefId.HasValue && bookingIds.Contains(n.RefId.Value))
            .Select(n => n.RefId!.Value)
            .ToHashSetAsync(cancellationToken);

        var sentTrainerSessionIds = await _context.Notifications
            .AsNoTracking()
            .Where(n => n.RefType == "TrainerSessionReminder" && n.RefId.HasValue && classSessionIds.Contains(n.RefId.Value))
            .Select(n => n.RefId!.Value)
            .ToHashSetAsync(cancellationToken);

        int sentCount = 0;

        foreach (var booking in upcomingBookings)
        {
            if (booking.Type == BookingType.Class && booking.ClassSession != null)
            {
                var session = booking.ClassSession;
                var className = session.GymClass?.Name ?? "Lớp học";
                var room = session.GymClass?.Room ?? string.Empty;
                var branchName = session.GymClass?.Branch?.Name ?? string.Empty;

                var sessionStartVn = SchedulingHelpers.Utc(session.StartAt).Add(SchedulingHelpers.VietnamOffset).ToString("dd/MM/yyyy HH:mm");
                if (booking.Member != null && !sentMemberBookingIds.Contains(booking.Id))
                {
                    await _notificationService.SendNotificationAsync(
                        booking.Member.UserId,
                        "Nhắc lịch học sắp diễn ra",
                        $"Lớp '{className}' của bạn sẽ bắt đầu lúc {sessionStartVn} tại phòng {room} ({branchName}).",
                        "SESSION_REMINDER",
                        "BookingReminder",
                        booking.Id,
                        cancellationToken);

                    sentMemberBookingIds.Add(booking.Id);
                    sentCount++;
                }

                if (session.Trainer != null && !sentTrainerSessionIds.Contains(session.Id))
                {
                    await _notificationService.SendNotificationAsync(
                        session.Trainer.UserId,
                        "Nhắc lịch dạy sắp diễn ra",
                        $"Bạn có lịch dạy lớp '{className}' lúc {sessionStartVn} tại phòng {room} ({branchName}).",
                        "SESSION_REMINDER",
                        "TrainerSessionReminder",
                        session.Id,
                        cancellationToken);

                    sentTrainerSessionIds.Add(session.Id);
                    sentCount++;
                }
            }
            else if (booking.Type == BookingType.PersonalTrainer && booking.Availability != null)
            {
                var slot = booking.Availability;
                var memberName = booking.Member?.User?.FullName ?? "Hội viên";
                var slotStartVn = SchedulingHelpers.Utc(slot.StartAt).Add(SchedulingHelpers.VietnamOffset).ToString("dd/MM/yyyy HH:mm");

                if (booking.Member != null && !sentMemberBookingIds.Contains(booking.Id))
                {
                    await _notificationService.SendNotificationAsync(
                        booking.Member.UserId,
                        "Nhắc lịch tập PT sắp diễn ra",
                        $"Buổi tập PT của bạn sẽ bắt đầu lúc {slotStartVn}.",
                        "SESSION_REMINDER",
                        "BookingReminder",
                        booking.Id,
                        cancellationToken);

                    sentMemberBookingIds.Add(booking.Id);
                    sentCount++;
                }

                if (slot.Trainer != null && !sentTrainerPtBookingIds.Contains(booking.Id))
                {
                    await _notificationService.SendNotificationAsync(
                        slot.Trainer.UserId,
                        "Nhắc lịch huấn luyện PT sắp diễn ra",
                        $"Bạn có buổi tập PT với hội viên {memberName} lúc {slotStartVn}.",
                        "SESSION_REMINDER",
                        "TrainerBookingReminder",
                        booking.Id,
                        cancellationToken);

                    sentTrainerPtBookingIds.Add(booking.Id);
                    sentCount++;
                }
            }
        }

        if (sentCount > 0)
        {
            _logger.LogInformation("BookingReminderJob: Đã gửi {Count} thông báo nhắc lịch (trước {Hours}h).", sentCount, reminderHours);
        }

        return sentCount;
    }

    public async Task<int> GenerateWeeklyClassSessionsAsync(CancellationToken cancellationToken = default)
    {
        var classIds = await _context.Classes
            .AsNoTracking()
            .Where(c => c.IsActive)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        int totalGenerated = 0;
        foreach (var classId in classIds)
        {
            try
            {
                var result = await _gymClassService.GenerateSessionsAsync(classId, cancellationToken);
                totalGenerated += result.GeneratedCount;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "WeeklySessionGeneratorJob: Lỗi khi sinh buổi học cho lớp {ClassId}.", classId);
            }
        }

        _logger.LogInformation("WeeklySessionGeneratorJob: Đã sinh thêm {Count} buổi học cho {ClassCount} lớp.", totalGenerated, classIds.Count);
        return totalGenerated;
    }

    private async Task<int> GetIntSettingAsync(string key, int defaultValue, CancellationToken cancellationToken)
    {
        var setting = await _context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SettingKey == key, cancellationToken);

        if (setting != null && int.TryParse(setting.SettingValue, out int parsed) && parsed > 0)
        {
            return parsed;
        }

        return defaultValue;
    }
}
