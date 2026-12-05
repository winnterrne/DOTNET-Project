using System.Security.Claims;
using DFGymCenter.Application.DTOs.Equipment;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/equipments")]
public class EquipmentsController : ApiControllerBase
{
    private readonly IEquipmentService _equipmentService;

    public EquipmentsController(IEquipmentService equipmentService)
    {
        _equipmentService = equipmentService;
    }

    [HttpGet]
    [Authorize]
    public async Task<ActionResult<IEnumerable<EquipmentDto>>> GetAll(
        [FromQuery] Guid? branchId,
        CancellationToken ct)
    {
        var result = await _equipmentService.GetAllAsync(branchId, ct);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [Authorize]
    public async Task<ActionResult<EquipmentDto>> GetById(Guid id, CancellationToken ct)
    {
        var result = await _equipmentService.GetByIdAsync(id, ct);
        return result == null ? NotFound(new { message = "Không tìm thấy thiết bị." }) : Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = "ADMIN,Admin")]
    public async Task<ActionResult<EquipmentDto>> Create(
        [FromBody] CreateEquipmentDto dto,
        CancellationToken ct)
    {
        var created = await _equipmentService.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    public async Task<ActionResult<EquipmentDto>> Update(
        Guid id,
        [FromBody] UpdateEquipmentDto dto,
        CancellationToken ct)
    {
        var updated = await _equipmentService.UpdateAsync(id, dto, ct);
        return updated == null ? NotFound(new { message = "Không tìm thấy thiết bị." }) : Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var found = await _equipmentService.DeleteAsync(id, ct);
        if (!found) return NotFound(new { message = "Không tìm thấy thiết bị." });
        return Ok(new { message = "Đã xóa hoặc thanh lý thiết bị thành công." });
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    public async Task<ActionResult<EquipmentDto>> UpdateStatus(
        Guid id,
        [FromBody] UpdateEquipmentStatusDto dto,
        CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        Guid? userId = Guid.TryParse(userIdStr, out var uid) ? uid : null;
        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        var updated = await _equipmentService.UpdateStatusAsync(id, dto.Status, userId, role, ct);
        return updated == null ? NotFound(new { message = "Không tìm thấy thiết bị." }) : Ok(updated);
    }

    [HttpGet("reports")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<EquipmentReportDto>>> GetReports(
        [FromQuery] Guid? equipmentId,
        [FromQuery] Guid? branchId,
        CancellationToken ct)
    {
        var result = await _equipmentService.GetReportsAsync(equipmentId, branchId, ct);
        return Ok(result);
    }

    [HttpPost("reports")]
    [Authorize]
    public async Task<ActionResult<EquipmentReportDto>> CreateReport(
        [FromBody] CreateEquipmentReportDto dto,
        CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized(new { message = "Token không hợp lệ." });

        var created = await _equipmentService.CreateReportAsync(userId, role, dto, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPatch("reports/{id:guid}/status")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    public async Task<ActionResult<EquipmentReportDto>> UpdateReportStatus(
        Guid id,
        [FromBody] UpdateReportStatusDto dto,
        CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized(new { message = "Token không hợp lệ." });

        var updated = await _equipmentService.UpdateReportStatusAsync(id, userId, role, dto, ct);
        return updated == null ? NotFound(new { message = "Không tìm thấy phiếu báo hỏng." }) : Ok(updated);
    }
}
