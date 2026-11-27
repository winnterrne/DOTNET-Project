using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/plans")]
public class MembershipPlansController : ApiControllerBase
{
    private readonly IMembershipPlanService _planService;

    public MembershipPlansController(IMembershipPlanService planService)
    {
        _planService = planService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(List<MembershipPlanDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<MembershipPlanDto>>> GetPlans(CancellationToken ct)
    {
        return Ok(await _planService.GetAllAsync(ct));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(MembershipPlanDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MembershipPlanDto>> CreatePlan([FromBody] CreatePlanDto dto, CancellationToken ct)
    {
        var created = await _planService.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(GetPlans), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(MembershipPlanDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MembershipPlanDto>> UpdatePlan(Guid id, [FromBody] UpdatePlanDto dto, CancellationToken ct)
    {
        return Ok(await _planService.UpdateAsync(id, dto, ct));
    }
}
