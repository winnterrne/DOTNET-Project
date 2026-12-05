using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/membership-plans")]
[Route("api/membershipplans")]
[Route("api/plans")]
public class MembershipPlansController : ApiControllerBase
{
    private readonly IMembershipPlanService _planService;

    public MembershipPlansController(IMembershipPlanService planService)
    {
        _planService = planService;
    }

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<MembershipPlanDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MembershipPlanDto>>> GetAll(
        [FromQuery] string? planType,
        CancellationToken cancellationToken)
    {
        var plans = await _planService.GetAllPlansAsync(planType, cancellationToken);
        return Ok(plans);
    }

    [HttpGet("pt")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<MembershipPlanDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MembershipPlanDto>>> GetPtPlans(CancellationToken cancellationToken)
    {
        var plans = await _planService.GetAllPlansAsync("PT", cancellationToken);
        return Ok(plans);
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(MembershipPlanDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MembershipPlanDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var plan = await _planService.GetPlanByIdAsync(id, cancellationToken);
        if (plan == null) return NotFound(new { message = "Không tìm thấy gói tập." });
        return Ok(plan);
    }

    [HttpPost]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(typeof(MembershipPlanDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MembershipPlanDto>> Create(
        [FromBody] CreateUpdateMembershipPlanRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _planService.CreatePlanAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(typeof(MembershipPlanDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MembershipPlanDto>> Update(
        Guid id,
        [FromBody] CreateUpdateMembershipPlanRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _planService.UpdatePlanAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _planService.DeletePlanAsync(id, cancellationToken);
        return NoContent();
    }
}
