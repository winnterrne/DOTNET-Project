using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/metric-types")]
[Route("api/metrictypes")]
public class MetricTypesController : ApiControllerBase
{
    private readonly IBodyMeasurementService _measurementService;

    public MetricTypesController(IBodyMeasurementService measurementService)
    {
        _measurementService = measurementService;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<MetricTypeDto>>> GetAll(
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _measurementService.GetMetricTypesAsync(includeInactive, cancellationToken));
    }

    [HttpPost]
    [Authorize(Roles = "ADMIN,Admin")]
    public async Task<ActionResult<MetricTypeDto>> Create(
        [FromBody] CreateUpdateMetricTypeRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _measurementService.CreateMetricTypeAsync(request, cancellationToken));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    public async Task<ActionResult<MetricTypeDto>> Update(
        Guid id,
        [FromBody] CreateUpdateMetricTypeRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _measurementService.UpdateMetricTypeAsync(id, request, cancellationToken));
    }
}
