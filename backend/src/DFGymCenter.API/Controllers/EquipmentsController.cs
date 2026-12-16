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

    /// <summary>Lấy danh sách thiết bị (lọc theo chi nhánh nếu có).</summary>
    [HttpGet]
    [Authorize]
    public async Task<ActionResult<IEnumerable<EquipmentDto>>> GetAll(
        [FromQuery] Guid? branchId,
        CancellationToken ct)
    {
        var (userId, role) = GetCallerIdentity();
        var result = await _equipmentService.GetAllAsync(branchId, userId, role, ct);
        return Ok(result);
    }

    /// <summary>Xem chi tiết thông tin một thiết bị theo mã.</summary>
    [HttpGet("{id:guid}")]
    [Authorize]
    public async Task<ActionResult<EquipmentDto>> GetById(Guid id, CancellationToken ct)
    {
        var (userId, role) = GetCallerIdentity();
        var result = await _equipmentService.GetByIdAsync(id, userId, role, ct);
        return result == null ? NotFound(new { message = "Không tìm thấy thiết bị." }) : Ok(result);
    }

    /// <summary>Thêm mới thiết bị tập luyện vào chi nhánh (Admin).</summary>
    [HttpPost]
    [Authorize(Roles = "ADMIN,Admin")]
    public async Task<ActionResult<EquipmentDto>> Create(
        [FromBody] CreateEquipmentDto dto,
        CancellationToken ct)
    {
        var created = await _equipmentService.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Cập nhật thông tin thiết bị (Admin).</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    public async Task<ActionResult<EquipmentDto>> Update(
        Guid id,
        [FromBody] UpdateEquipmentDto dto,
        CancellationToken ct)
    {
        var (userId, role) = GetCallerIdentity();
        if (userId == null)
            return Unauthorized(new { message = "Token không hợp lệ." });

        var updated = await _equipmentService.UpdateAsync(id, dto, userId.Value, role, ct);
        return updated == null ? NotFound(new { message = "Không tìm thấy thiết bị." }) : Ok(updated);
    }

    /// <summary>Xóa hoặc ngừng sử dụng thiết bị (Admin).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var (userId, role) = GetCallerIdentity();
        if (userId == null)
            return Unauthorized(new { message = "Token không hợp lệ." });

        var deleted = await _equipmentService.DeleteAsync(id, userId.Value, role, ct);
        return deleted ? NoContent() : NotFound(new { message = "Không tìm thấy thiết bị." });
    }

    /// <summary>Chuyển đổi trạng thái vận hành của thiết bị.</summary>
    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    public async Task<ActionResult<EquipmentDto>> UpdateStatus(
        Guid id,
        [FromBody] UpdateEquipmentStatusDto dto,
        CancellationToken ct)
    {
        var (userId, role) = GetCallerIdentity();
        if (userId == null)
            return Unauthorized(new { message = "Token không hợp lệ." });

        var updated = await _equipmentService.UpdateStatusAsync(id, dto.Status, userId.Value, role, ct);
        return updated == null ? NotFound(new { message = "Không tìm thấy thiết bị." }) : Ok(updated);
    }

    /// <summary>Lấy danh sách phiếu phản ánh sự cố thiết bị.</summary>
    [HttpGet("reports")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<EquipmentReportDto>>> GetReports(
        [FromQuery] Guid? equipmentId,
        [FromQuery] Guid? branchId,
        CancellationToken ct)
    {
        var (userId, role) = GetCallerIdentity();
        var result = await _equipmentService.GetReportsAsync(equipmentId, branchId, userId, role, ct);
        return Ok(result);
    }

    /// <summary>Gửi phiếu phản ánh sự cố thiết bị mới.</summary>
    [HttpPost("reports")]
    [Authorize]
    public async Task<ActionResult<EquipmentReportDto>> CreateReport(
        [FromBody] CreateEquipmentReportDto dto,
        CancellationToken ct)
    {
        var (userId, role) = GetCallerIdentity();
        if (userId == null)
            return Unauthorized(new { message = "Token không hợp lệ." });

        var created = await _equipmentService.CreateReportAsync(userId.Value, role, dto, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Cập nhật trạng thái xử lý và nhật ký khắc phục sự cố thiết bị.</summary>
    [HttpPatch("reports/{id:guid}/status")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    public async Task<ActionResult<EquipmentReportDto>> UpdateReportStatus(
        Guid id,
        [FromBody] UpdateReportStatusDto dto,
        CancellationToken ct)
    {
        var (userId, role) = GetCallerIdentity();
        if (userId == null)
            return Unauthorized(new { message = "Token không hợp lệ." });

        var updated = await _equipmentService.UpdateReportStatusAsync(id, userId.Value, role, dto, ct);
        return updated == null ? NotFound(new { message = "Không tìm thấy phiếu báo hỏng." }) : Ok(updated);
    }

    private (Guid? UserId, string Role) GetCallerIdentity()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return (Guid.TryParse(userIdStr, out var userId) ? userId : null, role);
    }
}
