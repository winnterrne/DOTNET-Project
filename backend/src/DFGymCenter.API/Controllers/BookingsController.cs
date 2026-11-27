using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[ApiController]
[Route("api/bookings")]
public class BookingsController : ApiControllerBase
{
    private readonly IClassBookingService _classBookingService;

    public BookingsController(IClassBookingService classBookingService)
    {
        _classBookingService = classBookingService;
    }

    /// <summary>
    /// Đặt chỗ lớp học nhóm (Class Booking).
    /// Kiểm tra IsActiveOn, Freeze, CanAccessBranch, Max_Bookings_Per_Month.
    /// Nếu lớp đầy -> Tự động đưa vào Waitlist_Entries (Priority_Level giảm dần, Registered_At tăng dần).
    /// </summary>
    [HttpPost("class")]
    [ProducesResponseType(typeof(BookingResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingResultDto>> BookClass([FromBody] ClassBookingRequest request, CancellationToken cancellationToken)
    {
        var currentUserId = GetCurrentUserId();
        var result = await _classBookingService.BookClassAsync(request, currentUserId, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Cổng hủy đặt chỗ duy nhất (DELETE /api/bookings/{id}):
    /// - Nếu là CLASS: Xử lý trực tiếp, chỉ hoàn lượt nếu trước CANCEL_DEADLINE_HOURS, luôn đôn người đầu hàng chờ (PROMOTED) và thông báo cho hai bên.
    /// - Nếu là PT: Chuyển tiếp sang IPTBookingService xử lý.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(typeof(CancelBookingResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CancelBookingResultDto>> CancelBooking(Guid id, [FromQuery] string? reason, CancellationToken cancellationToken)
    {
        var currentUserId = GetCurrentUserId();
        var result = await _classBookingService.CancelBookingAsync(id, currentUserId, reason, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Lấy lịch tập tổng hợp của hội viên (gồm cả lịch Lớp học, lịch PT và các buổi đang trong hàng chờ Waitlist).
    /// </summary>
    [HttpGet("my-schedules")]
    [ProducesResponseType(typeof(IReadOnlyList<MyScheduleItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MyScheduleItemDto>>> GetMySchedules(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        CancellationToken cancellationToken)
    {
        var currentUserId = GetCurrentUserId();
        var result = await _classBookingService.GetMySchedulesAsync(currentUserId, fromDate, toDate, cancellationToken);
        return Ok(result);
    }

    private Guid GetCurrentUserId()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (Guid.TryParse(userIdStr, out var userId))
        {
            return userId;
        }

        return Guid.Empty;
    }
}
