using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/system-settings")]
[Authorize(Roles = "ADMIN,Admin")]
public class SystemSettingsController : ApiControllerBase
{
    private readonly ISystemSettingService _settingService;

    public SystemSettingsController(ISystemSettingService settingService)
    {
        _settingService = settingService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(List<SystemSettingDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<SystemSettingDto>>> GetSettings([FromQuery] Guid? branchId, CancellationToken ct)
    {
        return Ok(await _settingService.GetAllSettingsAsync(branchId, ct));
    }

    [HttpPut]
    [ProducesResponseType(typeof(List<SystemSettingDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<SystemSettingDto>>> UpdateSettings([FromBody] UpdateSystemSettingsDto dto, CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        Guid? userId = Guid.TryParse(userIdStr, out var parsed) ? parsed : null;

        return Ok(await _settingService.UpdateSettingsAsync(userId, dto, ct));
    }
}
