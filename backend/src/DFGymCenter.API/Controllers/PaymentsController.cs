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

    /// <summary>Lấy lịch sử giao dịch thanh toán của hội viên hiện tại.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<PaymentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PaymentDto>>> GetMyPayments(CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized(new { message = "Vui lòng đăng nhập." });

        return Ok(await _paymentService.GetMyPaymentsByUserAsync(userId.Value, ct));
    }

    /// <summary>Tra cứu toàn bộ giao dịch thanh toán theo chi nhánh và trạng thái (Lễ tân / Admin).</summary>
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

    /// <summary>Khởi tạo giao dịch thanh toán trực tuyến qua cổng VNPay hoặc ZaloPay Sandbox.</summary>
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

    /// <summary>Xác thực chữ ký Return URL trả về từ VNPay và kích hoạt gói tập.</summary>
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

    /// <summary>Xác thực trạng thái đơn hàng trả về từ ZaloPay và kích hoạt gói tập.</summary>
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

    /// <summary>Nhận webhook IPN callback từ ZaloPay, kiểm tra HMAC-SHA256 và cập nhật thanh toán.</summary>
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

    /// <summary>Tạo giao dịch thanh toán cho gói đăng ký.</summary>
    [HttpPost("create")]
    [Authorize]
    [ProducesResponseType(typeof(CreatePaymentResultDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<CreatePaymentResultDto>> CreatePayment([FromBody] CreatePaymentDto dto, CancellationToken ct)
    {
        var memberId = await GetCurrentMemberIdAsync(ct);
        var result = await _paymentService.CreatePaymentAsync(memberId, dto, ct);
        return CreatedAtAction(nameof(GetMyPayments), result);
    }

    /// <summary>Xử lý callback xác nhận thanh toán theo tham số cổng trả về.</summary>
    [HttpGet("callback")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PaymentCallbackResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaymentCallbackResultDto>> PaymentCallback(CancellationToken ct)
    {
        var queryParams = Request.Query.ToDictionary(q => q.Key, q => q.Value.ToString());
        var result = await _paymentService.ProcessCallbackAsync(queryParams, ct);
        return Ok(result);
    }

    /// <summary>Thực hiện thanh toán lại cho giao dịch chưa hoàn tất.</summary>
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
