using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/body-measurements")]
public class BodyMeasurementsController : ApiControllerBase
{
    private readonly IBodyMeasurementService _measurementService;

    public BodyMeasurementsController(IBodyMeasurementService measurementService)
    {
        _measurementService = measurementService;
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<BodyMeasurementDto>>> GetMyMeasurements(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var list = await _measurementService.GetMemberMeasurementsAsync(userId.Value, cancellationToken);
        return Ok(list);
    }

    [HttpGet("recomposition")]
    [Authorize]
    [ProducesResponseType(typeof(BodyRecompositionDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BodyRecompositionDto>> GetBodyRecompositionAnalysis(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var analysis = await _measurementService.GetBodyRecompositionAnalysisAsync(userId.Value, cancellationToken);
        return Ok(analysis);
    }

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<BodyMeasurementDto>> CreateMeasurement(
        [FromBody] CreateBodyMeasurementRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var created = await _measurementService.CreateMeasurementAsync(userId.Value, request, cancellationToken);
        return Ok(created);
    }

    [HttpDelete("{id:guid}")]
    [Authorize]
    public async Task<IActionResult> DeleteMeasurement(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        await _measurementService.DeleteMeasurementAsync(userId.Value, id, cancellationToken);
        return NoContent();
    }

    [HttpGet("metric-types")]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<MetricTypeDto>>> GetMetricTypes(
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var list = await _measurementService.GetMetricTypesAsync(includeInactive, cancellationToken);
        return Ok(list);
    }

    [HttpPost("metric-types")]
    [Authorize(Roles = "ADMIN,Admin")]
    public async Task<ActionResult<MetricTypeDto>> CreateMetricType(
        [FromBody] CreateUpdateMetricTypeRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _measurementService.CreateMetricTypeAsync(request, cancellationToken);
        return Ok(created);
    }

    [HttpPut("metric-types/{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    public async Task<ActionResult<MetricTypeDto>> UpdateMetricType(
        Guid id,
        [FromBody] CreateUpdateMetricTypeRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _measurementService.UpdateMetricTypeAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    private Guid? GetCurrentUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? User.FindFirst("sub")?.Value
                    ?? User.FindFirst("id")?.Value;
        return Guid.TryParse(claim, out var guid) ? guid : null;
    }
}
