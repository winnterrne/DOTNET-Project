using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/bookings")]
public class BookingsController : ApiControllerBase
{
    private readonly IClassBookingService _classBookingService;

    public BookingsController(IClassBookingService classBookingService)
    {
        _classBookingService = classBookingService;
    }

    /// <summary>Lấy tổng hợp lịch tập sắp tới và hàng chờ của hội viên.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(MyScheduleSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MyScheduleSummaryDto>> GetMySchedule(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập để xem lịch của bạn." });

        var summary = await _classBookingService.GetMyScheduleAsync(userId.Value, cancellationToken);
        return Ok(summary);
    }

    /// <summary>Lấy danh sách đặt lớp học nhóm của hội viên hiện tại.</summary>
    [HttpGet("classes")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<BookingDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BookingDto>>> GetMyClassBookings(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập để xem danh sách đặt lớp." });

        var list = await _classBookingService.GetMyClassBookingsAsync(userId.Value, cancellationToken);
        return Ok(list);
    }

    /// <summary>Đăng ký tham gia buổi lớp học nhóm hoặc vào hàng chờ khi lớp đầy.</summary>
    [HttpPost("classes")]
    [Authorize(Roles = "MEMBER,ADMIN,Member,Admin")]
    [ProducesResponseType(typeof(RegisterClassResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RegisterClassResponseDto>> RegisterClass(
        [FromBody] BookClassRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập để đặt lớp học nhóm." });

        var result = await _classBookingService.RegisterClassSessionAsync(
            request.ClassSessionId, userId.Value, cancellationToken);
        return Ok(result);
    }

    /// <summary>Hủy đặt lớp học nhóm và tự động đôn người đầu hàng chờ.</summary>
    [HttpPost("classes/{bookingId:guid}/cancel")]
    [Authorize(Roles = "MEMBER,ADMIN,Member,Admin")]
    [ProducesResponseType(typeof(CancelBookingResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CancelBookingResultDto>> CancelClassBooking(
        Guid bookingId,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập để hủy lịch." });

        var result = await _classBookingService.CancelClassBookingAsync(bookingId, userId.Value, cancellationToken);
        return Ok(result);
    }

    /// <summary>Rời khỏi danh sách chờ của buổi lớp học nhóm.</summary>
    [HttpPost("waitlist/{waitlistEntryId:guid}/cancel")]
    [Authorize(Roles = "MEMBER,ADMIN,Member,Admin")]
    public async Task<IActionResult> CancelWaitlistEntry(
        Guid waitlistEntryId,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập để hủy danh sách chờ." });

        await _classBookingService.CancelWaitlistEntryAsync(waitlistEntryId, userId.Value, cancellationToken);
        return Ok(new { message = "Đã rời khỏi danh sách chờ." });
    }

    /// <summary>Gửi đánh giá 1--5 sao sau khi hoàn thành buổi tập.</summary>
    [HttpPost("{bookingId:guid}/review")]
    [Authorize(Roles = "MEMBER,ADMIN,Member,Admin")]
    [ProducesResponseType(typeof(BookingReviewDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<BookingReviewDto>> SubmitReview(
        Guid bookingId,
        [FromBody] CreateBookingReviewRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập để gửi đánh giá." });

        var review = await _classBookingService.SubmitBookingReviewAsync(bookingId, userId.Value, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, review);
    }

    /// <summary>Đặt lớp học nhóm theo mã buổi học (tự động xếp hàng chờ nếu đầy).</summary>
    [HttpPost("class")]
    [Authorize(Roles = "MEMBER,STAFF,ADMIN,Member,Staff,Admin")]
    [ProducesResponseType(typeof(BookingResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BookingResultDto>> BookClass([FromBody] ClassBookingRequest request, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized(new { message = "Vui lòng đăng nhập." });

        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        var result = await _classBookingService.BookClassAsync(request, userId.Value, role, cancellationToken);
        return Ok(result);
    }

    /// <summary>Hủy lịch đặt lớp nhóm hoặc lịch PT 1-kèm-1 theo mã đặt lịch.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(CancelBookingResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CancelBookingResultDto>> CancelBooking(Guid id, [FromQuery] string? reason, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized(new { message = "Vui lòng đăng nhập." });

        var result = await _classBookingService.CancelBookingAsync(id, userId.Value, reason, cancellationToken);
        return Ok(result);
    }

    /// <summary>Lấy thời khóa biểu tổng hợp (lớp nhóm, PT và hàng chờ) theo khoảng ngày.</summary>
    [HttpGet("my-schedules")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<MyScheduleItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MyScheduleItemDto>>> GetMySchedules(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized(new { message = "Vui lòng đăng nhập." });

        var result = await _classBookingService.GetMySchedulesAsync(userId.Value, fromDate, toDate, cancellationToken);
        return Ok(result);
    }

    private Guid? GetCurrentUserId()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? User.FindFirstValue("id");
        return Guid.TryParse(userIdStr, out var id) ? id : null;
    }
}
