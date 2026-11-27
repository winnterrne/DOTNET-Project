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

public class PaymentsController : ApiControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly IAppDbContext _context;

    public PaymentsController(IPaymentService paymentService, IAppDbContext context)
    {
        _paymentService = paymentService;
        _context = context;
    }

    [HttpPost("create")]
    [Authorize]
    [ProducesResponseType(typeof(CreatePaymentResultDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<CreatePaymentResultDto>> CreatePayment([FromBody] CreatePaymentDto dto, CancellationToken ct)
    {
        var memberId = await GetCurrentMemberIdAsync(ct);
        var result = await _paymentService.CreatePaymentAsync(memberId, dto, ct);
        return CreatedAtAction(nameof(GetMyPayments), result);
    }

    [HttpGet("callback")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PaymentCallbackResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaymentCallbackResultDto>> PaymentCallback(CancellationToken ct)
    {
        var queryParams = Request.Query.ToDictionary(q => q.Key, q => q.Value.ToString());
        var result = await _paymentService.ProcessCallbackAsync(queryParams, ct);
        return Ok(result);
    }

    [HttpPost("{id:guid}/retry")]
    [Authorize]
    [ProducesResponseType(typeof(CreatePaymentResultDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<CreatePaymentResultDto>> RetryPayment(Guid id, CancellationToken ct)
    {
        var memberId = await GetCurrentMemberIdAsync(ct);
        var result = await _paymentService.RetryPaymentAsync(memberId, id, ct);
        return CreatedAtAction(nameof(GetMyPayments), result);
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(List<PaymentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<PaymentDto>>> GetMyPayments(CancellationToken ct)
    {
        var memberId = await GetCurrentMemberIdAsync(ct);
        return Ok(await _paymentService.GetMyPaymentsAsync(memberId, ct));
    }

    [HttpGet]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(List<PaymentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<PaymentDto>>> GetAllPayments(
        [FromQuery] Guid? branchId,
        [FromQuery] PaymentStatus? status,
        CancellationToken ct)
    {
        return Ok(await _paymentService.GetAllPaymentsAsync(branchId, status, ct));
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
