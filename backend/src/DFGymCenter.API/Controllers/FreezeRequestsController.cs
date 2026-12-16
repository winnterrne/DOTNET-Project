using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/freeze-requests")]
public class FreezeRequestsController : ApiControllerBase
{
    private readonly IFreezeRequestService _freezeRequestService;

    public FreezeRequestsController(IFreezeRequestService freezeRequestService)
    {
        _freezeRequestService = freezeRequestService;
    }

    /// <summary>Lấy danh sách yêu cầu bảo lưu gói tập của hội viên hiện tại.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<FreezeRequestDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FreezeRequestDto>>> GetMyFreezeRequests(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized(new { message = "Vui lòng đăng nhập." });

        var list = await _freezeRequestService.GetMyFreezeRequestsAsync(userId.Value, cancellationToken);
        return Ok(list);
    }

    /// <summary>Lấy danh sách tất cả yêu cầu bảo lưu để Lễ tân / Admin xét duyệt.</summary>
    [HttpGet]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<FreezeRequestDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FreezeRequestDto>>> GetAllFreezeRequests(
        [FromQuery] string? status,
        [FromQuery] Guid? branchId,
        CancellationToken cancellationToken)
    {
        var staffUserId = GetCurrentUserId();
        if (staffUserId == null) return Unauthorized(new { message = "Vui lòng đăng nhập." });

        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var list = await _freezeRequestService.GetAllFreezeRequestsAsync(staffUserId.Value, role, status, branchId, cancellationToken);
        return Ok(list);
    }

    /// <summary>Tạo mới yêu cầu tạm ngưng gói tập (Freeze).</summary>
    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(FreezeRequestDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<FreezeRequestDto>> CreateFreezeRequest(
        [FromBody] CreateFreezeRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized(new { message = "Vui lòng đăng nhập." });

        var created = await _freezeRequestService.CreateFreezeRequestAsync(userId.Value, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Duyệt hoặc từ chối yêu cầu bảo lưu gói tập.</summary>
    [HttpPost("{id:guid}/handle")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(FreezeRequestDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FreezeRequestDto>> HandleFreezeRequest(
        Guid id,
        [FromBody] HandleFreezeRequest request,
        CancellationToken cancellationToken)
    {
        var staffUserId = GetCurrentUserId();
        if (staffUserId == null) return Unauthorized(new { message = "Vui lòng đăng nhập." });

        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var updated = await _freezeRequestService.HandleFreezeRequestAsync(staffUserId.Value, role, id, request, cancellationToken);
        return Ok(updated);
    }

    private Guid? GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(claim, out var id) ? id : null;
    }
}
