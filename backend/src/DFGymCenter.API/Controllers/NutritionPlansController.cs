using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/nutrition-plans")]
[Authorize]
public class NutritionPlansController : ApiControllerBase
{
    private readonly INutritionService _nutritionService;

    public NutritionPlansController(INutritionService nutritionService)
    {
        _nutritionService = nutritionService;
    }

    [HttpGet("context")]
    public async Task<ActionResult<NutritionContextDto>> GetContext(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var ctx = await _nutritionService.GetNutritionContextAsync(userId.Value, cancellationToken);
        return Ok(ctx);
    }

    [HttpGet("me")]
    public async Task<ActionResult<IReadOnlyList<NutritionPlanDto>>> GetMyPlans(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var plans = await _nutritionService.GetMyNutritionPlansAsync(userId.Value, cancellationToken);
        return Ok(plans);
    }

    [HttpPost("generate")]
    public async Task<ActionResult<NutritionPlanDto>> Generate(
        [FromBody] GenerateNutritionRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var plan = await _nutritionService.GenerateNutritionPlanAsync(userId.Value, request, cancellationToken);
        return Ok(plan);
    }

    private Guid? GetCurrentUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? User.FindFirst("sub")?.Value
                    ?? User.FindFirst("id")?.Value;

        return Guid.TryParse(claim, out var guid) ? guid : null;
    }
}
