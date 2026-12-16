using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IClassBookingService
{
    /// <summary>Đặt chỗ buổi học nhóm (hoặc xếp hàng chờ Waitlist theo thứ tự ưu tiên nếu đầy).</summary>
    Task<RegisterClassResponseDto> RegisterClassSessionAsync(
        Guid classSessionId,
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    /// <summary>Hủy đặt lớp nhóm, hoàn lượt đúng hạn và tự động đôn người đầu hàng chờ.</summary>
    Task<CancelBookingResultDto> CancelClassBookingAsync(
        Guid bookingId,
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    /// <summary>Rời khỏi hàng chờ lớp học nhóm.</summary>
    Task CancelWaitlistEntryAsync(
        Guid waitlistEntryId,
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    /// <summary>Đóng và chuyển hết hạn các lượt chờ quá hạn cutoff trước giờ học.</summary>
    Task<int> ProcessWaitlistCutoffAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Lấy tổng hợp lịch tập và danh sách chờ của hội viên.</summary>
    Task<MyScheduleSummaryDto> GetMyScheduleAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    /// <summary>Lấy danh sách đặt lớp nhóm của hội viên.</summary>
    Task<IReadOnlyList<BookingDto>> GetMyClassBookingsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    /// <summary>Gửi đánh giá 1--5 sao sau khi hoàn thành buổi học.</summary>
    Task<BookingReviewDto> SubmitBookingReviewAsync(
        Guid bookingId,
        Guid currentUserId,
        CreateBookingReviewRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Đặt lịch lớp học nhóm và trả về kết quả giữ chỗ hoặc chờ.</summary>
    Task<BookingResultDto> BookClassAsync(ClassBookingRequest request, Guid currentUserId, string callerRole = "MEMBER", CancellationToken cancellationToken = default);
    /// <summary>Hủy đặt lớp hoặc điều phối hủy lịch PT theo mã booking.</summary>
    Task<CancelBookingResultDto> CancelBookingAsync(Guid bookingId, Guid currentUserId, string? reason = null, CancellationToken cancellationToken = default);
    /// <summary>Lấy danh sách lịch tập tổng hợp (lớp nhóm, PT và hàng chờ) theo khoảng ngày.</summary>
    Task<IReadOnlyList<MyScheduleItemDto>> GetMySchedulesAsync(Guid currentUserId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
}
