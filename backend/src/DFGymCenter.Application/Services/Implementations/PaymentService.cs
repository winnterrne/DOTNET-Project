using System.Data;
using System.Security.Cryptography;
using System.Text;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.Common.Options;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;

using INotificationService = DFGymCenter.Application.Services.Interfaces.INotificationService;

namespace DFGymCenter.Application.Services.Implementations;

public class PaymentService : IPaymentService
{
    private readonly IPaymentRepository _paymentRepo;
    private readonly IMembershipRepository _membershipRepo;
    private readonly IMemberRepository _memberRepo;
    private readonly INotificationService _notificationService;
    private readonly ISystemSettingService _settingService;
    private readonly PaymentSecurityOptions _paymentSecurityOptions;
    private readonly IUnitOfWork _unitOfWork;

    public PaymentService(
        IPaymentRepository paymentRepo,
        IMembershipRepository membershipRepo,
        IMemberRepository memberRepo,
        INotificationService notificationService,
        ISystemSettingService settingService,
        PaymentSecurityOptions paymentSecurityOptions,
        IUnitOfWork unitOfWork)
    {
        _paymentRepo = paymentRepo;
        _membershipRepo = membershipRepo;
        _memberRepo = memberRepo;
        _notificationService = notificationService;
        _settingService = settingService;
        _paymentSecurityOptions = paymentSecurityOptions;
        _unitOfWork = unitOfWork;
    }

    public async Task<CreatePaymentResultDto> CreatePaymentAsync(Guid memberId, CreatePaymentDto dto, CancellationToken ct = default)
    {
        var membership = await _membershipRepo.GetByIdWithDetailsAsync(dto.MembershipId, ct)
            ?? throw new NotFoundException($"Không tìm thấy gói đăng ký: {dto.MembershipId}");

        if (membership.MemberId != memberId)
            throw new DomainException("Bạn không có quyền thanh toán cho gói đăng ký này.");

        if (membership.Status != MembershipStatus.Pending)
            throw new DomainException("Chỉ có thể thanh toán cho gói đang ở trạng thái PENDING.");

        if (await _paymentRepo.HasCompletedPaymentForMembershipAsync(membership.Id, ct))
            throw new DomainException("Gói đăng ký này đã được thanh toán thành công trước đó.");

        var method = NormalizeMethod(dto.Method);

        var oldPendings = await _paymentRepo.GetPendingByMembershipIdAsync(membership.Id, ct);
        foreach (var old in oldPendings)
        {
            old.Status = PaymentStatus.Failed;
        }

        var payment = new Payment
        {
            MembershipId = membership.Id,
            Amount = membership.Plan.Price,
            Method = method,
            Status = PaymentStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        await _paymentRepo.AddAsync(payment, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var created = await _paymentRepo.GetByIdWithDetailsAsync(payment.Id, ct);
        var paymentUrl = await BuildSignedPaymentUrlAsync(payment.Id, payment.Amount, method, ct);

        return new CreatePaymentResultDto(MembershipMappingHelpers.MapPaymentDto(created!), paymentUrl);
    }

    public async Task<PaymentCallbackResultDto> ProcessCallbackAsync(IDictionary<string, string> queryParams, CancellationToken ct = default)
    {
        if (!ValidateGatewaySignature(queryParams))
            throw new ValidationException("Chữ ký xác thực từ cổng thanh toán không hợp lệ.");

        var paymentIdStr = GetParam(queryParams, "paymentId", "vnp_TxnRef", "orderId");
        if (!Guid.TryParse(paymentIdStr, out var paymentId))
            throw new ValidationException("Mã giao dịch (paymentId) không hợp lệ.");

        return await _unitOfWork.ExecuteInTransactionAsync(async innerCt =>
        {
            var payment = await _paymentRepo.GetByIdWithDetailsAsync(paymentId, innerCt)
                ?? throw new NotFoundException($"Không tìm thấy giao dịch thanh toán: {paymentId}");

            if (payment.Status == PaymentStatus.Completed)
            {
                return new PaymentCallbackResultDto(
                    true,
                    "Giao dịch đã được xử lý thành công trước đó.",
                    payment.Id,
                    payment.MembershipId,
                    payment.Status,
                    payment.Membership.Status,
                    AlreadyProcessed: true
                );
            }

            var txnCode = GetParam(queryParams, "gatewayTxnCode", "vnp_TransactionNo", "transId");
            var isSuccess = IsGatewaySuccess(queryParams);
            var now = DateTime.UtcNow;

            if (isSuccess)
            {
                payment.Status = PaymentStatus.Completed;
                payment.PaidAt = now;
                payment.GatewayTxnCode = string.IsNullOrWhiteSpace(txnCode) ? $"TXN-{now:yyyyMMddHHmmss}" : txnCode;

                payment.Membership.Status = MembershipStatus.Active;
                payment.Membership.RemainingSessions = payment.Membership.Plan.PtSessions;

                await _unitOfWork.SaveChangesAsync(innerCt);

                await _notificationService.SendAsync(
                    payment.Membership.Member.UserId,
                    "PAYMENT_SUCCESS",
                    "Thanh toán thành công",
                    $"Gói {payment.Membership.Plan.Name} đã được kích hoạt thành công.",
                    "Payment",
                    payment.Id,
                    innerCt);

                return new PaymentCallbackResultDto(
                    true,
                    "Thanh toán thành công. Gói tập đã được kích hoạt.",
                    payment.Id,
                    payment.MembershipId,
                    payment.Status,
                    payment.Membership.Status,
                    AlreadyProcessed: false
                );
            }

            payment.Status = PaymentStatus.Failed;
            if (!string.IsNullOrWhiteSpace(txnCode))
                payment.GatewayTxnCode = txnCode;

            await _unitOfWork.SaveChangesAsync(innerCt);

            await _notificationService.SendAsync(
                payment.Membership.Member.UserId,
                "PAYMENT_FAILED",
                "Thanh toán thất bại",
                $"Giao dịch cho gói {payment.Membership.Plan.Name} không thành công. Bạn có thể thử thanh toán lại.",
                "Payment",
                payment.Id,
                innerCt);

            return new PaymentCallbackResultDto(
                false,
                "Thanh toán thất bại. Gói tập vẫn ở trạng thái chờ để bạn thử lại.",
                payment.Id,
                payment.MembershipId,
                payment.Status,
                payment.Membership.Status,
                AlreadyProcessed: false
            );
        }, IsolationLevel.Serializable, ct);
    }

    public async Task<CreatePaymentResultDto> RetryPaymentAsync(Guid memberId, Guid paymentId, CancellationToken ct = default)
    {
        var oldPayment = await _paymentRepo.GetByIdWithDetailsAsync(paymentId, ct)
            ?? throw new NotFoundException($"Không tìm thấy giao dịch: {paymentId}");

        if (oldPayment.Membership.MemberId != memberId)
            throw new DomainException("Bạn không có quyền thử lại giao dịch này.");

        if (oldPayment.Status != PaymentStatus.Failed)
            throw new DomainException("Chỉ có thể thử lại các giao dịch đã thất bại (FAILED).");

        if (oldPayment.Membership.Status != MembershipStatus.Pending)
            throw new DomainException("Gói đăng ký không còn ở trạng thái chờ thanh toán (PENDING).");

        return await CreatePaymentAsync(memberId, new CreatePaymentDto(oldPayment.MembershipId, oldPayment.Method), ct);
    }

    public async Task<List<PaymentDto>> GetMyPaymentsAsync(Guid memberId, CancellationToken ct = default)
    {
        var list = await _paymentRepo.GetByMemberIdWithDetailsAsync(memberId, ct);
        return list.Select(p => MembershipMappingHelpers.MapPaymentDto(p)).ToList();
    }

    public async Task<IReadOnlyList<PaymentDto>> GetMyPaymentsByUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var member = await _memberRepo.GetByUserIdWithUserAsync(userId, asNoTracking: true, cancellationToken);
        if (member == null) return Array.Empty<PaymentDto>();

        var payments = await _paymentRepo.GetByMemberIdWithDetailsAsync(member.Id, cancellationToken);
        return payments.Select(p => MembershipMappingHelpers.MapPaymentDto(p, member.User.FullName)).ToList();
    }

    public async Task<List<PaymentDto>> GetAllPaymentsAsync(Guid? branchId = null, PaymentStatus? status = null, CancellationToken ct = default)
    {
        var list = status.HasValue
            ? await _paymentRepo.GetAllWithDetailsAsync(branchId, status, ct)
            : (await _paymentRepo.GetAllWithDetailsAsync(branchId, take: 300, ct)).ToList();

        return list.Select(p => MembershipMappingHelpers.MapPaymentDto(p)).ToList();
    }

    private async Task<string> BuildSignedPaymentUrlAsync(Guid paymentId, decimal amount, string method, CancellationToken ct)
    {
        var returnUrl = Environment.GetEnvironmentVariable("PAYMENT_RETURN_URL")
            ?? await _settingService.GetValueAsync("PAYMENT_RETURN_URL", "http://localhost:5173/payment-return", null, ct);

        var rawData = $"amount={amount:0}&method={method}&paymentId={paymentId}";
        var signature = ComputeHmacSha256(rawData, GetHashSecret());
        return $"{returnUrl}?{rawData}&signature={signature}";
    }

    private bool ValidateGatewaySignature(IDictionary<string, string> queryParams)
    {
        var receivedSig = GetParam(queryParams, "signature", "vnp_SecureHash");
        if (string.IsNullOrWhiteSpace(receivedSig))
            return false;

        var filtered = queryParams
            .Where(kv => !string.Equals(kv.Key, "signature", StringComparison.OrdinalIgnoreCase) &&
                         !string.Equals(kv.Key, "vnp_SecureHash", StringComparison.OrdinalIgnoreCase) &&
                         !string.Equals(kv.Key, "vnp_SecureHashType", StringComparison.OrdinalIgnoreCase))
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => $"{kv.Key}={kv.Value}");

        var rawData = string.Join("&", filtered);
        var expectedSig = ComputeHmacSha256(rawData, GetHashSecret());

        return string.Equals(receivedSig, expectedSig, StringComparison.OrdinalIgnoreCase);
    }

    private string GetHashSecret()
    {
        var secret = Environment.GetEnvironmentVariable("PAYMENT_HASH_SECRET");
        if (!string.IsNullOrWhiteSpace(secret))
            return secret;

        if (!string.IsNullOrWhiteSpace(_paymentSecurityOptions.LegacyHashSecret))
            return _paymentSecurityOptions.LegacyHashSecret;

        throw new InvalidOperationException("Chưa cấu hình PAYMENT_HASH_SECRET hoặc PaymentSettings:LegacyHashSecret.");
    }

    private static string ComputeHmacSha256(string data, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static bool IsGatewaySuccess(IDictionary<string, string> queryParams)
    {
        var vnpCode = GetParam(queryParams, "vnp_ResponseCode");
        if (!string.IsNullOrEmpty(vnpCode)) return vnpCode == "00";

        var momoCode = GetParam(queryParams, "resultCode");
        if (!string.IsNullOrEmpty(momoCode)) return momoCode == "0";

        var status = GetParam(queryParams, "status");
        return string.Equals(status, "SUCCESS", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetParam(IDictionary<string, string> dict, params string[] keys)
    {
        foreach (var key in keys)
        {
            var match = dict.FirstOrDefault(kv => string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(match.Key) && !string.IsNullOrWhiteSpace(match.Value))
                return match.Value;
        }
        return string.Empty;
    }

    private static string NormalizeMethod(string method)
    {
        var normalized = (method ?? "ZALOPAY").Trim().ToUpperInvariant();
        if (normalized is not ("ZALOPAY" or "VNPAY" or "MOMO" or "CASH" or "CARD" or "BANKING"))
            throw new ValidationException("Phương thức thanh toán chỉ hỗ trợ ZALOPAY, VNPAY, MOMO, CARD, BANKING hoặc CASH.");

        return normalized switch
        {
            "ZALOPAY" => "ZaloPay",
            "VNPAY" => "VNPay",
            "MOMO" => "MoMo",
            "CARD" => "Card",
            "BANKING" => "Banking",
            _ => "Cash"
        };
    }
}
