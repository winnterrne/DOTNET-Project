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

    /// <summary>Lấy danh sách các mốc đo cơ thể của hội viên hiện tại.</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<BodyMeasurementDto>>> GetMyMeasurements(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var list = await _measurementService.GetMemberMeasurementsAsync(userId.Value, cancellationToken);
        return Ok(list);
    }

    /// <summary>Phân tích xu hướng Body Recomposition (giảm mỡ, tăng cơ) từ các mốc đo.</summary>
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

    /// <summary>Tạo mới một mốc đo chỉ số cơ thể và tự động tính BMI.</summary>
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

    /// <summary>Xóa một mốc đo cơ thể (bảo vệ mốc khởi điểm IsInitial).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize]
    public async Task<IActionResult> DeleteMeasurement(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        await _measurementService.DeleteMeasurementAsync(userId.Value, id, cancellationToken);
        return NoContent();
    }

    /// <summary>Lấy danh mục các loại chỉ số đo cơ thể đang kích hoạt.</summary>
    [HttpGet("metric-types")]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<MetricTypeDto>>> GetMetricTypes(
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var list = await _measurementService.GetMetricTypesAsync(includeInactive, cancellationToken);
        return Ok(list);
    }

    /// <summary>Thêm mới một loại chỉ số đo mở rộng (Admin).</summary>
    [HttpPost("metric-types")]
    [Authorize(Roles = "ADMIN,Admin")]
    public async Task<ActionResult<MetricTypeDto>> CreateMetricType(
        [FromBody] CreateUpdateMetricTypeRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _measurementService.CreateMetricTypeAsync(request, cancellationToken);
        return Ok(created);
    }

    /// <summary>Cập nhật thông tin loại chỉ số đo mở rộng (Admin).</summary>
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
