using DFGymCenter.Application.Common.Interfaces;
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
    private readonly IAppDbContext _context;
    private readonly IUnitOfWork _unitOfWork;

    public PTBookingService(
        IBookingRepository bookingRepository,
        INotificationService notificationService,
        IAppDbContext context,
        IUnitOfWork unitOfWork)
    {
        _bookingRepository = bookingRepository;
        _notificationService = notificationService;
        _context = context;
        _unitOfWork = unitOfWork;
    }

    public async Task CancelPTBookingAsync(Guid bookingId, Guid currentUserId, string? reason = null, CancellationToken cancellationToken = default)
    {
        var booking = await _context.Bookings
            .Include(b => b.Member)
                .ThenInclude(m => m.User)
            .Include(b => b.Membership)
            .Include(b => b.Availability)
                .ThenInclude(a => a!.Trainer)
                    .ThenInclude(t => t.User)
            .FirstOrDefaultAsync(b => b.Id == bookingId, cancellationToken);

        if (booking == null)
        {
            throw new NotFoundException($"Không tìm thấy lượt đặt PT với mã: {bookingId}");
        }

        if (booking.Type != BookingType.PersonalTrainer)
        {
            throw new ValidationException("Lượt đặt này không phải là buổi tập PT với huấn luyện viên cá nhân.");
        }

        if (booking.Status == BookingStatus.Cancelled)
        {
            throw new ValidationException("Buổi tập PT này đã bị hủy trước đó.");
        }

        // Hủy booking
        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAt = DateTime.UtcNow;

        // Mở lại slot rảnh cho huấn luyện viên
        if (booking.Availability != null)
        {
            booking.Availability.IsBooked = false;
        }

        // Hoàn lại lượt tập cho hội viên nếu có gói tập
        if (booking.Membership != null)
        {
            booking.Membership.RemainingSessions += 1;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Gửi thông báo tới hội viên
        var memberUserId = booking.Member?.UserId;
        if (memberUserId.HasValue)
        {
            var startAtStr = booking.Availability != null ? booking.Availability.StartAt.ToString("dd/MM/yyyy HH:mm") : "đã lên lịch";
            await _notificationService.SendNotificationAsync(
                memberUserId.Value,
                "Hủy lịch tập PT thành công",
                $"Lịch tập PT với huấn luyện viên vào lúc {startAtStr} đã được hủy thành công. Lượt tập đã được hoàn lại.",
                "INFO",
                "Booking",
                booking.Id,
                cancellationToken);
        }

        // Gửi thông báo tới Huấn luyện viên
        var trainerUserId = booking.Availability?.Trainer?.UserId;
        if (trainerUserId.HasValue)
        {
            var startAtStr = booking.Availability != null ? booking.Availability.StartAt.ToString("dd/MM/yyyy HH:mm") : "đã lên lịch";
            var memberName = booking.Member?.User?.FullName ?? "Hội viên";
            var reasonText = !string.IsNullOrWhiteSpace(reason) ? $" Lý do: {reason}" : string.Empty;
            await _notificationService.SendNotificationAsync(
                trainerUserId.Value,
                "Hội viên hủy lịch tập PT",
                $"{memberName} đã hủy buổi tập PT lúc {startAtStr}.{reasonText} Khung giờ này đã được mở lại.",
                "WARNING",
                "Booking",
                booking.Id,
                cancellationToken);
        }
    }
}
