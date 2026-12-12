using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.API.Controllers;

[Route("api/payments")]
public class PaymentsController : ApiControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly IPaymentGatewayService _paymentGatewayService;
    private readonly IAppDbContext _context;
    private readonly IConfiguration? _configuration;
    private readonly IWebHostEnvironment? _environment;

    public PaymentsController(
        IPaymentService paymentService,
        IPaymentGatewayService paymentGatewayService,
        IAppDbContext context,
        IConfiguration? configuration = null,
        IWebHostEnvironment? environment = null)
    {
        _paymentService = paymentService;
        _paymentGatewayService = paymentGatewayService;
        _context = context;
        _configuration = configuration;
        _environment = environment;
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<PaymentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PaymentDto>>> GetMyPayments(CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized(new { message = "Vui lòng đăng nhập." });

        return Ok(await _paymentService.GetMyPaymentsByUserAsync(userId.Value, ct));
    }

    [HttpGet]
    [Authorize(Roles = "STAFF,ADMIN,Staff,Admin")]
    [ProducesResponseType(typeof(List<PaymentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<PaymentDto>>> GetAllPayments(
        [FromQuery] Guid? branchId,
        [FromQuery] PaymentStatus? status,
        CancellationToken ct)
    {
        return Ok(await _paymentService.GetAllPaymentsAsync(branchId, status, ct));
    }

    // ================= OOAD PAYMENT GATEWAY (VNPAY & ZALOPAY SANDBOX) =================

    [HttpPost("process")]
    [Authorize]
    public async Task<ActionResult<ProcessPaymentRespone>> ProcessPayment(
        [FromBody] ProcessPaymentRequest request,
        CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized(new { message = "Vui lòng đăng nhập." });

        if (string.IsNullOrWhiteSpace(request.IpAddr))
        {
            var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();
            if (!string.IsNullOrWhiteSpace(remoteIp))
            {
                request.IpAddr = remoteIp == "::1" ? "127.0.0.1" : remoteIp;
            }
        }

        var isDevelopment = _environment?.IsDevelopment() ?? false;
        if (!string.IsNullOrWhiteSpace(request.ReturnUrl))
        {
            if (!CorsOriginValidator.IsOriginAllowed(request.ReturnUrl, _configuration, isDevelopment))
            {
                request.ReturnUrl = null;
            }
        }
        else
        {
            var safeOrigin = CorsOriginValidator.ResolveSafeFrontendOrigin(
                Request.Headers.Origin.FirstOrDefault(),
                Request.Headers.Referer.FirstOrDefault(),
                _configuration,
                isDevelopment);
            if (!string.IsNullOrWhiteSpace(safeOrigin))
            {
                request.ReturnUrl = $"{safeOrigin}/payment-return";
            }
        }

        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        var result = await _paymentGatewayService.ProcessPaymentAsync(request, userId.Value, role, ct);
        return Ok(result);
    }

    [HttpGet("vnpay-return")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PaymentVerificationResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaymentVerificationResult>> VnpayReturn(
        [FromQuery] Dictionary<string, string> queryParams,
        CancellationToken ct)
    {
        var result = await _paymentGatewayService.VerifyVnpayReturnAsync(queryParams, ct);
        return Ok(result);
    }

    [HttpGet("zalopay-return")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PaymentVerificationResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaymentVerificationResult>> ZaloPayReturn(
        [FromQuery] string apptransid,
        CancellationToken ct)
    {
        var result = await _paymentGatewayService.VerifyZaloPayReturnAsync(apptransid, ct);
        return Ok(result);
    }

    [HttpPost("zalopay-callback")]
    [AllowAnonymous]
    public async Task<IActionResult> ZaloPayCallback(
        [FromBody] ZaloPayCallbackRequest request,
        CancellationToken ct)
    {
        var ok = await _paymentGatewayService.HandleZaloPayCallbackAsync(request.Data, request.Mac, ct);
        if (ok)
            return Ok(new { return_code = 1, return_message = "success" });

        return Ok(new { return_code = 0, return_message = "mac not equal or order not found" });
    }

    // ================= LEGACY ENDPOINTS =================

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
