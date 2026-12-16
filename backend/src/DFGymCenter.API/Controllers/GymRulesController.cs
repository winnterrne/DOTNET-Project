using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/gym-rules")]
public class GymRulesController : ApiControllerBase
{
    private readonly IGymRuleService _ruleService;

    public GymRulesController(IGymRuleService ruleService)
    {
        _ruleService = ruleService;
    }

    /// <summary>Lấy danh sách nội quy phòng tập (lọc theo chi nhánh nếu có).</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(List<GymRuleDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<GymRuleDto>>> GetRules(
        [FromQuery] Guid? branchId,
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default)
    {
        var canSeeInactive = includeInactive && (User.IsInRole("ADMIN") || User.IsInRole("Admin"));
        return Ok(await _ruleService.GetRulesAsync(branchId, canSeeInactive, ct));
    }

    /// <summary>Thêm mới nội quy phòng tập và gửi thông báo tới phạm vi áp dụng (Admin).</summary>
    [HttpPost]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(typeof(GymRuleDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<GymRuleDto>> CreateRule([FromBody] CreateGymRuleDto dto, CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        Guid? userId = Guid.TryParse(userIdStr, out var parsed) ? parsed : null;

        var created = await _ruleService.CreateAsync(userId, dto, ct);
        return CreatedAtAction(nameof(GetRules), new { id = created.Id }, created);
    }

    /// <summary>Cập nhật nội dung hoặc phạm vi nội quy phòng tập (Admin).</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(typeof(GymRuleDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GymRuleDto>> UpdateRule(Guid id, [FromBody] UpdateGymRuleDto dto, CancellationToken ct)
    {
        return Ok(await _ruleService.UpdateAsync(id, dto, ct));
    }

    /// <summary>Xóa nội quy phòng tập (Admin).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteRule(Guid id, CancellationToken ct)
    {
        await _ruleService.DeleteAsync(id, ct);
        return NoContent();
    }
}
