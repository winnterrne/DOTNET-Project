using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.API.Controllers;

[Authorize]
[Route("api/memberships")]
public class MembershipsController : ApiControllerBase
{
    private readonly IMembershipService _membershipService;
    private readonly IAppDbContext _context;

    public MembershipsController(IMembershipService membershipService, IAppDbContext context)
    {
        _membershipService = membershipService;
        _context = context;
    }

    /// <summary>Lấy danh sách các gói hội viên / gói PT của người dùng hiện tại.</summary>
    [HttpGet("me")]
    [ProducesResponseType(typeof(IReadOnlyList<MembershipDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MembershipDto>>> GetMyMemberships(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized(new { message = "Vui lòng đăng nhập." });

        var list = await _membershipService.GetMyMembershipsByUserAsync(userId.Value, cancellationToken);
        return Ok(list);
    }

    /// <summary>Mua mới hoặc gia hạn nối tiếp gói tập kèm xử lý thanh toán.</summary>
    [HttpPost("purchase")]
    public async Task<ActionResult> Purchase(
        [FromBody] PurchaseMembershipRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized(new { message = "Vui lòng đăng nhập để mua gói tập." });

        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        var (membership, payment) = await _membershipService.PurchaseAsync(userId.Value, request, role, cancellationToken);
        var activated = membership.Status.Equals(nameof(MembershipStatus.Active), StringComparison.OrdinalIgnoreCase);
        return Ok(new
        {
            membership,
            payment,
            success = activated,
            message = activated
                ? "Thanh toán thành công – gói đã được kích hoạt!"
                : request.DeferPayment
                    ? "Đã tạo đơn gói tập ở trạng thái chờ thanh toán."
                    : "Thanh toán thất bại – gói đang chờ thanh toán lại."
        });
    }

    /// <summary>Thực hiện thanh toán lại cho gói tập đang chờ thanh toán.</summary>
    [HttpPost("{id:guid}/retry-payment")]
    public async Task<ActionResult> RetryPayment(
        Guid id,
        [FromBody] RetryPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized(new { message = "Vui lòng đăng nhập." });

        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        var (membership, payment) = await _membershipService.RetryPaymentAsync(userId.Value, id, request, role, cancellationToken);
        var activated = membership.Status.Equals(nameof(MembershipStatus.Active), StringComparison.OrdinalIgnoreCase);
        return Ok(new
        {
            membership,
            payment,
            success = activated,
            message = activated
                ? "Thanh toán thành công – gói đã được kích hoạt!"
                : "Thanh toán thất bại – bạn có thể thử thanh toán lại."
        });
    }

    /// <summary>Đăng ký mua mới một gói hội viên.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(MembershipDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MembershipDto>> BuyMembership([FromBody] BuyMembershipDto dto, CancellationToken ct)
    {
        var memberId = await GetCurrentMemberIdAsync(ct);
        var result = await _membershipService.BuyMembershipAsync(memberId, dto, ct);
        return CreatedAtAction(nameof(GetMyMemberships), result);
    }

    /// <summary>Gia hạn gói hội viên hiện có.</summary>
    [HttpPost("renew")]
    [ProducesResponseType(typeof(MembershipDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MembershipDto>> RenewMembership([FromBody] RenewMembershipDto dto, CancellationToken ct)
    {
        var memberId = await GetCurrentMemberIdAsync(ct);
        var result = await _membershipService.RenewMembershipAsync(memberId, dto, ct);
        return CreatedAtAction(nameof(GetMyMemberships), result);
    }

    private Guid? GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(claim, out var id) ? id : null;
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
