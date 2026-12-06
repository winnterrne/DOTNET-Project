using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/checkins")]
public class CheckinsController : ApiControllerBase
{
    private readonly ICheckinService _checkinService;

    public CheckinsController(ICheckinService checkinService)
    {
        _checkinService = checkinService;
    }

    // ================= OOAD KIOSK & RECEPTIONIST ENDPOINTS =================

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
        var staffUserId = GetCurrentUserId();
        if (staffUserId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập với tài khoản Lễ tân hoặc Admin." });

        var result = await _checkinService.CheckOutManualAsync(request, staffUserId.Value, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/checkout")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(CheckinOperationResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CheckinOperationResultDto>> CheckOutById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var staffUserId = GetCurrentUserId();
        if (staffUserId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập với tài khoản Lễ tân hoặc Admin." });

        var result = await _checkinService.CheckOutByIdAsync(id, staffUserId.Value, cancellationToken);
        return Ok(result);
    }

    [HttpGet("active")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<CheckinDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CheckinDto>>> GetActiveCheckins(
        [FromQuery] Guid? branchId,
        CancellationToken cancellationToken)
    {
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var includeSensitive = User.Identity?.IsAuthenticated == true
            && (role.Equals("STAFF", StringComparison.OrdinalIgnoreCase)
                || role.Equals("ADMIN", StringComparison.OrdinalIgnoreCase));

        var active = await _checkinService.GetActiveCheckinsAsync(branchId, includeSensitive, cancellationToken);
        return Ok(active);
    }

    [HttpGet]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<CheckinDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CheckinDto>>> GetHistory(
        [FromQuery] Guid? branchId,
        [FromQuery] string? method,
        [FromQuery] DateTime? date,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var staffUserId = GetCurrentUserId();
        if (staffUserId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập với tài khoản Lễ tân hoặc Admin." });

        var history = await _checkinService.GetHistoryAsync(
            staffUserId.Value, branchId, method, date, fromDate, toDate, search, cancellationToken);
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

    // ================= DOTNET LEGACY COMPATIBILITY ENDPOINTS =================

    [HttpPost("scan")]
    [AllowAnonymous]
    public async Task<IActionResult> Scan([FromBody] CheckinScanRequest request, CancellationToken cancellationToken)
    {
        var result = await _checkinService.ScanAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpGet("occupancy/{branchId:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetOccupancyAsync(Guid branchId, CancellationToken cancellationToken)
    {
        var count = await _checkinService.GetOccupancyAsync(branchId, cancellationToken);
        return Ok(new { branchId, occupancy = count });
    }

    private Guid? GetCurrentUserId()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(userIdStr, out var id) ? id : null;
    }
}
