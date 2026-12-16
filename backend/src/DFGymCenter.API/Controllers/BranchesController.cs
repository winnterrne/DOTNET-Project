using DFGymCenter.Application.DTOs.Branch;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

public class BranchesController : ApiControllerBase
{
    private readonly IBranchService _branchService;

    public BranchesController(IBranchService branchService)
    {
        _branchService = branchService;
    }

    /// <summary>Lấy danh sách tất cả chi nhánh phòng tập.</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IEnumerable<BranchDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<BranchDto>>> GetBranches(CancellationToken cancellationToken)
    {
        var branches = await _branchService.GetAllBranchesAsync(cancellationToken);
        return Ok(branches);
    }

    /// <summary>Xem thông tin chi tiết một chi nhánh theo mã.</summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(BranchDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BranchDto>> GetBranchById(Guid id, CancellationToken cancellationToken)
    {
        var branch = await _branchService.GetBranchByIdAsync(id, cancellationToken);
        if (branch == null)
            return NotFound(new { message = $"Không tìm thấy chi nhánh với mã: {id}" });

        return Ok(branch);
    }

    /// <summary>Tạo mới chi nhánh phòng tập kèm danh sách phòng (Admin).</summary>
    [HttpPost]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(typeof(BranchDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<BranchDto>> CreateBranch([FromBody] CreateBranchDto dto, CancellationToken cancellationToken)
    {
        var created = await _branchService.CreateBranchAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetBranchById), new { id = created.Id }, created);
    }

    /// <summary>Cập nhật thông tin và danh sách phòng của chi nhánh (Admin).</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(typeof(BranchDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BranchDto>> UpdateBranch(Guid id, [FromBody] UpdateBranchDto dto, CancellationToken cancellationToken)
    {
        var updated = await _branchService.UpdateBranchAsync(id, dto, cancellationToken);
        if (updated == null)
            return NotFound(new { message = $"Không tìm thấy chi nhánh với mã: {id}" });

        return Ok(updated);
    }

    /// <summary>Xóa hoặc vô hiệu hóa chi nhánh nếu đã phát sinh dữ liệu (Admin).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    public async Task<IActionResult> DeleteBranch(Guid id, CancellationToken cancellationToken)
    {
        var (deleted, deactivated, message) = await _branchService.DeleteBranchAsync(id, cancellationToken);
        return Ok(new { deleted, deactivated, message });
    }
}
