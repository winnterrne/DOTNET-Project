using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.API.Controllers;

[Authorize]
public class MembershipsController : ApiControllerBase
{
    private readonly IMembershipService _membershipService;
    private readonly IAppDbContext _context;

    public MembershipsController(IMembershipService membershipService, IAppDbContext context)
    {
        _membershipService = membershipService;
        _context = context;
    }

    [HttpPost]
    [ProducesResponseType(typeof(MembershipDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MembershipDto>> BuyMembership([FromBody] BuyMembershipDto dto, CancellationToken ct)
    {
        var memberId = await GetCurrentMemberIdAsync(ct);
        var result = await _membershipService.BuyMembershipAsync(memberId, dto, ct);
        return CreatedAtAction(nameof(GetMyMemberships), result);
    }

    [HttpPost("renew")]
    [ProducesResponseType(typeof(MembershipDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MembershipDto>> RenewMembership([FromBody] RenewMembershipDto dto, CancellationToken ct)
    {
        var memberId = await GetCurrentMemberIdAsync(ct);
        var result = await _membershipService.RenewMembershipAsync(memberId, dto, ct);
        return CreatedAtAction(nameof(GetMyMemberships), result);
    }

    [HttpGet("me")]
    [ProducesResponseType(typeof(List<MembershipDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<MembershipDto>>> GetMyMemberships(CancellationToken ct)
    {
        var memberId = await GetCurrentMemberIdAsync(ct);
        return Ok(await _membershipService.GetMyMembershipsAsync(memberId, ct));
    }

    private async Task<Guid> GetCurrentMemberIdAsync(CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? throw new UnauthorizedAccessException("Không xác định được người dùng.");

        if (!Guid.TryParse(userIdStr, out var userId))
            throw new UnauthorizedAccessException("Mã người dùng trong token không hợp lệ.");

        var member = await _context.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.UserId == userId, ct)
            ?? throw new NotFoundException("Tài khoản chưa có hồ sơ hội viên.");

        return member.Id;
    }
}
