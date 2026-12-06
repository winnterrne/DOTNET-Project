using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

/// <summary>
/// Controller phục vụ Lễ tân / Admin tìm kiếm và tra cứu thông tin Hội viên.
/// </summary>
[Route("api/members")]
public class MembersController : ApiControllerBase
{
    private readonly IAuthService _authService;

    public MembersController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Lễ tân tìm kiếm hội viên theo tên, SĐT, email hoặc mã thẻ.
    /// GET /api/members?search=
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(IEnumerable<MemberDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<MemberDto>>> SearchMembers(
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var members = await _authService.SearchMembersAsync(search, cancellationToken);
        return Ok(members);
    }

    /// <summary>
    /// Lễ tân / Admin xem chi tiết hồ sơ hội viên.
    /// GET /api/members/{id}
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(MemberDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MemberDto>> GetMemberById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var member = await _authService.GetMemberByIdAsync(id, cancellationToken);
        return Ok(member);
    }

    /// <summary>
    /// Lễ tân / Admin tạo tài khoản hội viên mới tại quầy (tự động cấp mã thẻ ACTIVE).
    /// POST /api/members
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(MemberDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MemberDto>> CreateMember(
        [FromBody] CreateMemberRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _authService.CreateMemberAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>
    /// Lễ tân / Admin cập nhật thông tin hội viên.
    /// PUT /api/members/{id}
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(MemberDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MemberDto>> UpdateMember(
        Guid id,
        [FromBody] UpdateMemberRequest request,
        CancellationToken cancellationToken)
    {
        var callerRole = User.FindFirstValue(ClaimTypes.Role)
            ?? User.FindFirstValue("role")
            ?? string.Empty;
        var updated = await _authService.UpdateMemberAsync(id, request, callerRole, cancellationToken);
        return Ok(updated);
    }
}
