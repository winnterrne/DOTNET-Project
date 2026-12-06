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

public class PTBookingService : IPTBookingService
{
    private readonly IBookingRepository _bookingRepository;
    private readonly INotificationService _notificationService;
    private readonly ISystemSettingService _settingService;
    private readonly BusinessRuleOptions _ruleOptions;
    private readonly IAppDbContext _context;
    private readonly IUnitOfWork _unitOfWork;

    public PTBookingService(
        IBookingRepository bookingRepository,
        INotificationService notificationService,
        ISystemSettingService settingService,
        BusinessRuleOptions ruleOptions,
        IAppDbContext context,
        IUnitOfWork unitOfWork)
    {
        _bookingRepository = bookingRepository;
        _notificationService = notificationService;
        _settingService = settingService;
        _ruleOptions = ruleOptions;
        _context = context;
        _unitOfWork = unitOfWork;
    }

    public async Task<CancelBookingResultDto> CancelPTBookingAsync(Guid bookingId, Guid currentUserId, string? reason = null, CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var booking = await _context.Bookings
                .Include(b => b.Member)
                    .ThenInclude(m => m.User)
                .Include(b => b.Membership)
                .Include(b => b.Availability)
                    .ThenInclude(a => a!.Trainer)
                        .ThenInclude(t => t.User)
                .FirstOrDefaultAsync(b => b.Id == bookingId, ct)
                ?? throw new NotFoundException($"Không tìm thấy lượt đặt PT với mã: {bookingId}");

            if (booking.Member?.UserId != currentUserId)
            {
                throw new UnauthorizedAccessException("Bạn không có quyền hủy lịch tập PT của hội viên khác.");
            }

            if (booking.Type != BookingType.PersonalTrainer)
            {
                throw new ValidationException("Lượt đặt này không phải là buổi tập PT với huấn luyện viên cá nhân.");
            }

            if (booking.Status != BookingStatus.Pending && booking.Status != BookingStatus.Confirmed)
            {
                throw new ValidationException("Chỉ có thể hủy buổi tập PT đang chờ duyệt hoặc đã xác nhận.");
            }

            var nowUtc = DateTime.UtcNow;
            if (booking.Availability != null && SchedulingHelpers.Utc(booking.Availability.StartAt) <= nowUtc)
            {
                throw new ValidationException("Buổi tập PT đã bắt đầu hoặc đã kết thúc, không thể hủy.");
            }

            var defaultDeadline = _ruleOptions.CancelDeadlineHours > 0 ? _ruleOptions.CancelDeadlineHours : 4;
            var cancelDeadlineHours = await _settingService.GetIntAsync(
                "CANCEL_DEADLINE_HOURS",
                defaultDeadline,
                booking.Availability?.Trainer?.BranchId,
                ct);

            var wasPending = booking.Status == BookingStatus.Pending;
            var isTimely = wasPending || booking.Availability == null ||
                (SchedulingHelpers.Utc(booking.Availability.StartAt) - nowUtc).TotalHours >= cancelDeadlineHours;

            booking.Status = isTimely ? BookingStatus.Cancelled : BookingStatus.LateCancelled;
            booking.CancelledAt = nowUtc;

            // Mở lại slot rảnh cho huấn luyện viên
            if (booking.Availability != null)
            {
                booking.Availability.IsBooked = false;
            }

            // Chỉ hoàn lại lượt tập nếu còn trong hạn hủy hoặc đang chờ duyệt
            if (isTimely && booking.Membership != null)
            {
                booking.Membership.RemainingSessions += 1;
            }

            await _unitOfWork.SaveChangesAsync(ct);

            var startAtStr = booking.Availability != null
                ? SchedulingHelpers.Utc(booking.Availability.StartAt).Add(SchedulingHelpers.VietnamOffset).ToString("dd/MM/yyyy HH:mm")
                : "đã lên lịch";
            var notifType = wasPending ? "PT_REQUEST_CANCELLED" : "BOOKING_CANCELLED";

            // Gửi thông báo tới hội viên
            var memberUserId = booking.Member?.UserId;
            if (memberUserId.HasValue)
            {
                await _notificationService.SendNotificationAsync(
                    memberUserId.Value,
                    "Hủy lịch tập PT",
                    isTimely
                        ? $"Lịch tập PT với huấn luyện viên vào lúc {startAtStr} đã được hủy đúng hạn. Lượt tập đã được hoàn lại."
                        : $"Lịch tập PT vào lúc {startAtStr} đã hủy muộn (dưới {cancelDeadlineHours} giờ), lượt tập không được hoàn lại.",
                    notifType,
                    "Booking",
                    booking.Id,
                    ct);
            }

            // Gửi thông báo tới Huấn luyện viên
            var trainerUserId = booking.Availability?.Trainer?.UserId;
            if (trainerUserId.HasValue)
            {
                var memberName = booking.Member?.User?.FullName ?? "Hội viên";
                var reasonText = !string.IsNullOrWhiteSpace(reason) ? $" Lý do: {reason.Trim()}" : string.Empty;
                await _notificationService.SendNotificationAsync(
                    trainerUserId.Value,
                    "Hội viên hủy lịch tập PT",
                    $"{memberName} đã hủy buổi tập PT lúc {startAtStr}.{reasonText} Khung giờ này đã được mở lại.",
                    notifType,
                    "Booking",
                    booking.Id,
                    ct);
            }

            return new CancelBookingResultDto
            {
                BookingId = booking.Id,
                Status = booking.Status.ToString(),
                IsTimely = isTimely,
                QuotaRefunded = isTimely,
                IsRefunded = isTimely,
                PromotedWaitlist = false,
                Message = isTimely
                    ? "Đã hủy lịch hẹn PT thành công và hoàn lại buổi tập vào gói của bạn."
                    : $"Đã hủy lịch hẹn PT sát giờ (dưới {cancelDeadlineHours} giờ). Buổi tập không được hoàn lại."
            };
        }, System.Data.IsolationLevel.Serializable, cancellationToken);
    }
}
