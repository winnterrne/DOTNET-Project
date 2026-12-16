using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/staff")]
public class StaffController : ApiControllerBase
{
    private readonly ICheckinService _checkinService;

    public StaffController(ICheckinService checkinService)
    {
        _checkinService = checkinService;
    }

    /// <summary>Lấy số liệu Dashboard vận hành quầy lễ tân (khách đang có mặt, lượt check-in, thiết bị).</summary>
    [HttpGet("dashboard")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(StaffDashboardDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StaffDashboardDto>> GetDashboard(
        [FromQuery] Guid? branchId,
        CancellationToken cancellationToken)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized(new { message = "Vui lòng đăng nhập với tài khoản Lễ tân hoặc Admin." });

        var dashboard = await _checkinService.GetStaffDashboardAsync(userId, branchId, cancellationToken);
        return Ok(dashboard);
    }
}
