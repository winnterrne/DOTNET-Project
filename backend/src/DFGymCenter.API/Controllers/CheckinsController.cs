using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

/// <summary>
/// Controller vận hành Check-in / Check-out (Quét thẻ/QR tại Kiosk, nhập thủ công tại quầy lễ tân,
/// tra cứu người đang tập và lịch sử ra/vào).
/// </summary>
[Route("api/checkins")]
public class CheckinsController : ApiControllerBase
{
    private readonly ICheckinService _checkinService;

    public CheckinsController(ICheckinService checkinService)
    {
        _checkinService = checkinService;
    }

    [HttpPost("card")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CheckinOperationResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CheckinOperationResultDto>> CheckInByCard(
        [FromBody] CardCheckinRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _checkinService.CheckInByCardAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("card/checkout")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CheckinOperationResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CheckinOperationResultDto>> CheckOutByCard(
        [FromBody] CardCheckoutRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _checkinService.CheckOutByCardAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("manual")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(CheckinOperationResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CheckinOperationResultDto>> CheckInManual(
        [FromBody] ManualCheckinRequest request,
        CancellationToken cancellationToken)
    {
        var staffUserId = GetCurrentUserId();
        if (staffUserId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập với tài khoản Lễ tân hoặc Admin." });

        var result = await _checkinService.CheckInManualAsync(request, staffUserId.Value, cancellationToken);
        return Ok(result);
    }

    [HttpPost("manual/checkout")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(CheckinOperationResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CheckinOperationResultDto>> CheckOutManual(
        [FromBody] ManualCheckoutRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _checkinService.CheckOutManualAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/checkout")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(CheckinOperationResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CheckinOperationResultDto>> CheckOutById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _checkinService.CheckOutByIdAsync(id, cancellationToken);
        return Ok(result);
    }

    [HttpGet("active")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<CheckinDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CheckinDto>>> GetActiveCheckins(
        [FromQuery] Guid? branchId,
        CancellationToken cancellationToken)
    {
        var active = await _checkinService.GetActiveCheckinsAsync(branchId, cancellationToken);
        return Ok(active);
    }

    [HttpGet]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<CheckinDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CheckinDto>>> GetHistory(
        [FromQuery] Guid? branchId,
        [FromQuery] string? method,
        [FromQuery] DateTime? date,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var history = await _checkinService.GetHistoryAsync(branchId, method, date, search, cancellationToken);
        return Ok(history);
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<CheckinDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CheckinDto>>> GetMyHistory(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập để xem lịch sử check-in." });

        var history = await _checkinService.GetMyHistoryAsync(userId.Value, cancellationToken);
        return Ok(history);
    }

    [HttpGet("staff-dashboard")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(StaffDashboardDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StaffDashboardDto>> GetStaffDashboard(
        [FromQuery] Guid? branchId,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập." });

        var data = await _checkinService.GetStaffDashboardAsync(userId.Value, branchId, cancellationToken);
        return Ok(data);
    }

    [HttpPost("auto-checkout")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    public async Task<ActionResult> RunAutoCheckout(CancellationToken cancellationToken)
    {
        var closedCount = await _checkinService.AutoCheckoutExpiredSessionsAsync(cancellationToken);
        return Ok(new
        {
            closedCount,
            message = $"Đã tự động check-out {closedCount} lượt quá giờ đóng cửa."
        });
    }

    private Guid? GetCurrentUserId()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(userIdStr, out var id) ? id : null;
    }
}
