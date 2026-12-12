using System.Data;
using System.Text.Json;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Services.Payments;

public class PaymentGatewayService : IPaymentGatewayService
{
    private readonly AppDbContext _context;
    private readonly IEnumerable<IPaymentStrategy> _strategies;
    private readonly IRealtimeNotifier? _realtimeNotifier;

    public PaymentGatewayService(
        AppDbContext context,
        IEnumerable<IPaymentStrategy> strategies,
        IRealtimeNotifier? realtimeNotifier = null)
    {
        _context = context;
        _strategies = strategies;
        _realtimeNotifier = realtimeNotifier;
    }

    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public async Task<ProcessPaymentRespone> ProcessPaymentAsync(
        ProcessPaymentRequest request,
        Guid currentUserId,
        string currentUserRole,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
            throw new ValidationException("IdempotencyKey không được để trống.");

        var isPrivileged = currentUserRole.Equals("ADMIN", StringComparison.OrdinalIgnoreCase)
            || currentUserRole.Equals("STAFF", StringComparison.OrdinalIgnoreCase)
            || currentUserRole.Equals("RECEPTIONIST", StringComparison.OrdinalIgnoreCase);

        if (!isPrivileged && !request.UseSandbox)
            throw new UnauthorizedAccessException("Hội viên bắt buộc phải thanh toán qua cổng thanh toán (UseSandbox = true).");

        var membership = await _context.Memberships
            .Include(m => m.Plan)
            .Include(m => m.Branch)
            .Include(m => m.Member).ThenInclude(mem => mem.User)
            .FirstOrDefaultAsync(m => m.Id == request.MembershipId, ct)
            ?? throw new NotFoundException("Không tìm thấy thông tin gói đăng ký.");

        if (!isPrivileged && membership.Member?.UserId != currentUserId)
            throw new UnauthorizedAccessException("Bạn không có quyền thanh toán gói đăng ký của hội viên khác.");

        var existingPayment = await _context.Payments
            .Include(p => p.Membership).ThenInclude(m => m.Member).ThenInclude(mem => mem.User)
            .Include(p => p.Membership).ThenInclude(m => m.Plan)
            .Include(p => p.Membership).ThenInclude(m => m.Branch)
            .FirstOrDefaultAsync(p => p.IdempotencyKey == request.IdempotencyKey, ct);

        if (existingPayment != null)
        {
            if (existingPayment.MembershipId != request.MembershipId
                || (!isPrivileged && existingPayment.Membership?.Member?.UserId != currentUserId))
            {
                throw new ValidationException("IdempotencyKey đã được sử dụng cho một giao dịch khác.");
            }

            return new ProcessPaymentRespone
            {
                Success = existingPayment.Status == PaymentStatus.Completed
                    || (existingPayment.Status == PaymentStatus.Pending && !string.IsNullOrEmpty(existingPayment.PaymentUrl)),
                IsIdempotent = true,
                MembershipId = existingPayment.MembershipId,
                MembershipStatus = existingPayment.Membership?.Status.ToString() ?? string.Empty,
                PaymentUrl = existingPayment.PaymentUrl,
                Payment = MapPaymentDto(existingPayment),
                ErrorMessage = existingPayment.FailureReason
            };
        }

        if (membership.Status != MembershipStatus.Pending)
            throw new ValidationException("Gói đăng ký này đã được thanh toán hoặc không còn ở trạng thái chờ thanh toán.");

        var hasCompleted = await _context.Payments.AnyAsync(
            p => p.MembershipId == membership.Id && p.Status == PaymentStatus.Completed,
            ct);
        if (hasCompleted)
            throw new ValidationException("Gói đăng ký này đã được thanh toán thành công trước đó.");

        var upperMethod = (request.Method ?? "ZALOPAY").Trim().ToUpperInvariant();
        string normStrategyMethod;
        string displayMethod;
        if (upperMethod is "VNPAY" or "CARD")
        {
            normStrategyMethod = "CARD";
            displayMethod = "VNPay";
        }
        else if (upperMethod is "ZALOPAY" or "WALLET")
        {
            normStrategyMethod = "WALLET";
            displayMethod = "ZaloPay";
        }
        else
        {
            throw new ValidationException($"Hệ thống chỉ hỗ trợ thanh toán qua VNPay hoặc ZaloPay (không hỗ trợ: {request.Method}).");
        }

        var strategy = _strategies.FirstOrDefault(s => s.Method == normStrategyMethod)
            ?? throw new ValidationException($"Phương thức thanh toán này không được hỗ trợ: {request.Method}");

        var context = new PaymentContext
        {
            MembershipId = membership.Id,
            OrderCode = $"MEM{membership.Id.ToString()[..6].ToUpper()}",
            UseSandbox = request.UseSandbox,
            IpAddress = request.IpAddr,
            ReturnUrl = request.ReturnUrl
        };

        var gatewayResult = await strategy.ChargeAsync(membership.Plan.Price, request.MockSuccess, context, ct);

        Guid? notifyUserId = null;
        string? notifyTitle = null;
        string? notifyContent = null;
        Payment payment;

        await using (var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            // Kiểm tra lại IdempotencyKey & trạng thái gói bên trong transaction Serializable để tránh race condition
            var txExisting = await _context.Payments
                .Include(p => p.Membership).ThenInclude(m => m.Member).ThenInclude(mem => mem.User)
                .Include(p => p.Membership).ThenInclude(m => m.Plan)
                .Include(p => p.Membership).ThenInclude(m => m.Branch)
                .FirstOrDefaultAsync(p => p.IdempotencyKey == request.IdempotencyKey, ct);

            if (txExisting != null)
            {
                await tx.RollbackAsync(ct);
                if (txExisting.MembershipId != request.MembershipId
                    || (!isPrivileged && txExisting.Membership?.Member?.UserId != currentUserId))
                {
                    throw new ValidationException("IdempotencyKey đã được sử dụng cho một giao dịch khác.");
                }

                return new ProcessPaymentRespone
                {
                    Success = txExisting.Status == PaymentStatus.Completed
                        || (txExisting.Status == PaymentStatus.Pending && !string.IsNullOrEmpty(txExisting.PaymentUrl)),
                    IsIdempotent = true,
                    MembershipId = txExisting.MembershipId,
                    MembershipStatus = txExisting.Membership?.Status.ToString() ?? string.Empty,
                    PaymentUrl = txExisting.PaymentUrl,
                    Payment = MapPaymentDto(txExisting),
                    ErrorMessage = txExisting.FailureReason
                };
            }

            await _context.Entry(membership).ReloadAsync(ct);
            if (membership.Status != MembershipStatus.Pending)
                throw new ValidationException("Gói đăng ký này đã được thanh toán hoặc không còn ở trạng thái chờ thanh toán.");

            if (await _context.Payments.AnyAsync(p => p.MembershipId == membership.Id && p.Status == PaymentStatus.Completed, ct))
                throw new ValidationException("Gói đăng ký này đã được thanh toán thành công trước đó.");

            var now = DateTime.UtcNow;
            payment = new Payment
            {
                MembershipId = membership.Id,
                Amount = membership.Plan.Price,
                Method = displayMethod,
                IdempotencyKey = request.IdempotencyKey,
                PaymentUrl = gatewayResult.PaymentUrl,
                Status = gatewayResult.PaymentUrl != null
                    ? PaymentStatus.Pending
                    : (gatewayResult.Success ? PaymentStatus.Completed : PaymentStatus.Failed),
                GatewayTxnCode = gatewayResult.TransactionRef,
                FailureReason = gatewayResult.ErrorMessage,
                CreatedAt = now,
                PaidAt = gatewayResult.Success && gatewayResult.PaymentUrl == null ? now : null
            };

            payment.Membership = membership;
            _context.Payments.Add(payment);

            if (payment.Status == PaymentStatus.Completed)
            {
                (notifyUserId, notifyTitle, notifyContent) = await CompletePaymentAndActivateMembershipAsync(payment, ct);
            }
            else
            {
                await _context.SaveChangesAsync(ct);
            }

            await tx.CommitAsync(ct);
        }

        if (_realtimeNotifier != null && notifyUserId.HasValue && notifyTitle != null)
        {
            await _realtimeNotifier.NotifyUsersAsync(new[] { notifyUserId.Value }, notifyTitle, notifyContent, ct);
        }

        return new ProcessPaymentRespone
        {
            Success = gatewayResult.Success,
            IsIdempotent = false,
            MembershipId = membership.Id,
            MembershipStatus = membership.Status.ToString(),
            PaymentUrl = gatewayResult.PaymentUrl,
            Payment = MapPaymentDto(payment),
            ErrorMessage = gatewayResult.ErrorMessage
        };
    }

    public async Task<PaymentVerificationResult> VerifyVnpayReturnAsync(
        IDictionary<string, string> queryParams,
        CancellationToken ct = default)
    {
        var cardStrategy = _strategies.OfType<CardPaymentStrategy>().FirstOrDefault()
            ?? throw new InvalidOperationException("Chưa cấu hình CardPaymentStrategy cho VNPay.");

        queryParams.TryGetValue("vnp_TxnRef", out var txnRef);
        queryParams.TryGetValue("vnp_ResponseCode", out var responseCode);
        queryParams.TryGetValue("vnp_TransactionStatus", out var txnStatus);
        queryParams.TryGetValue("vnp_TransactionNo", out var vnpTxnNo);
        queryParams.TryGetValue("vnp_BankCode", out var bankCode);

        if (!cardStrategy.VerifyVnpaySignature(queryParams))
        {
            return new PaymentVerificationResult
            {
                Success = false,
                Status = "InvalidSignature",
                Provider = "VNPay",
                VerifiedBy = "VNPay Sandbox (HMAC-SHA512)",
                TransactionCode = txnRef,
                Message = "Chữ ký bảo mật HMAC-SHA512 từ VNPay không hợp lệ.",
                ErrorMessage = "Invalid VNPay SecureHash."
            };
        }

        if (string.IsNullOrWhiteSpace(txnRef))
        {
            return new PaymentVerificationResult
            {
                Success = false,
                Status = "NotFound",
                Provider = "VNPay",
                VerifiedBy = "VNPay Sandbox (HMAC-SHA512)",
                Message = "Thiếu mã giao dịch vnp_TxnRef.",
                ErrorMessage = "Missing vnp_TxnRef."
            };
        }

        var payment = await _context.Payments
            .Include(p => p.Membership).ThenInclude(m => m.Plan)
            .Include(p => p.Membership).ThenInclude(m => m.Branch)
            .Include(p => p.Membership).ThenInclude(m => m.Member).ThenInclude(mem => mem.User)
            .FirstOrDefaultAsync(p => p.GatewayTxnCode == txnRef, ct);

        if (payment == null)
        {
            return new PaymentVerificationResult
            {
                Success = false,
                Status = "NotFound",
                Provider = "VNPay",
                VerifiedBy = "VNPay Sandbox (HMAC-SHA512)",
                TransactionCode = txnRef,
                Message = "Không tìm thấy giao dịch tương ứng trong hệ thống.",
                ErrorMessage = "Payment transaction not found."
            };
        }

        if (!queryParams.TryGetValue("vnp_Amount", out var vnpAmountStr)
            || !long.TryParse(vnpAmountStr, out var vnpAmount)
            || vnpAmount != (long)(payment.Amount * 100))
        {
            return new PaymentVerificationResult
            {
                Success = false,
                Status = "InvalidAmount",
                Provider = "VNPay",
                VerifiedBy = "VNPay Sandbox (HMAC-SHA512)",
                TransactionCode = payment.GatewayTxnCode,
                Amount = payment.Amount,
                MembershipId = payment.MembershipId,
                MembershipStatus = payment.Membership.Status.ToString(),
                Message = "Số tiền xác thực từ VNPay không hợp lệ hoặc không khớp với giá trị đơn hàng.",
                ErrorMessage = "VNPay amount missing or mismatch."
            };
        }

        var isOk = responseCode == "00" && (string.IsNullOrEmpty(txnStatus) || txnStatus == "00");
        Guid? notifyUserId = null;
        string? notifyTitle = null;
        string? notifyContent = null;

        await using (var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            await _context.Entry(payment).ReloadAsync(ct);
            await _context.Entry(payment.Membership).ReloadAsync(ct);

            if (isOk)
            {
                if (payment.Status != PaymentStatus.Completed)
                {
                    (notifyUserId, notifyTitle, notifyContent) = await CompletePaymentAndActivateMembershipAsync(payment, ct);
                }
            }
            else if (payment.Status == PaymentStatus.Pending)
            {
                payment.Status = PaymentStatus.Failed;
                payment.FailureReason = responseCode == "24"
                    ? "Khách hàng đã hủy giao dịch trên cổng VNPay."
                    : $"Thanh toán VNPay thất bại (Mã lỗi: {responseCode}).";
                await _context.SaveChangesAsync(ct);
            }

            await tx.CommitAsync(ct);
        }

        if (_realtimeNotifier != null && notifyUserId.HasValue && notifyTitle != null)
        {
            await _realtimeNotifier.NotifyUsersAsync(new[] { notifyUserId.Value }, notifyTitle, notifyContent, ct);
        }

        if (isOk)
        {
            return new PaymentVerificationResult
            {
                Success = true,
                Status = "Completed",
                Provider = "VNPay",
                VerifiedBy = "VNPay Sandbox (HMAC-SHA512)",
                TransactionCode = payment.GatewayTxnCode,
                GatewayTransactionNo = vnpTxnNo,
                BankCode = bankCode,
                Amount = payment.Amount,
                PlanName = payment.Membership.Plan.Name,
                MembershipId = payment.MembershipId,
                MembershipStatus = payment.Membership.Status.ToString(),
                PaidAt = Utc(payment.PaidAt),
                Message = "VNPay đã xác thực chữ ký HMAC-SHA512 và xác nhận thanh toán thành công."
            };
        }

        return new PaymentVerificationResult
        {
            Success = false,
            Status = "Failed",
            Provider = "VNPay",
            VerifiedBy = "VNPay Sandbox (HMAC-SHA512)",
            TransactionCode = payment.GatewayTxnCode,
            GatewayTransactionNo = vnpTxnNo,
            BankCode = bankCode,
            Amount = payment.Amount,
            PlanName = payment.Membership.Plan.Name,
            MembershipId = payment.MembershipId,
            MembershipStatus = payment.Membership.Status.ToString(),
            Message = payment.FailureReason ?? "Giao dịch VNPay không thành công.",
            ErrorMessage = payment.FailureReason
        };
    }

    public async Task<PaymentVerificationResult> VerifyZaloPayReturnAsync(
        string appTransId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(appTransId))
        {
            return new PaymentVerificationResult
            {
                Success = false,
                Status = "BadRequest",
                Provider = "ZaloPay",
                VerifiedBy = "ZaloPay Sandbox API /v2/query (HMAC-SHA256)",
                Message = "Thiếu mã giao dịch apptransid từ ZaloPay.",
                ErrorMessage = "Missing apptransid."
            };
        }

        var walletStrategy = _strategies.OfType<WalletPaymentStrategy>().FirstOrDefault()
            ?? throw new InvalidOperationException("Chưa cấu hình WalletPaymentStrategy cho ZaloPay.");

        var payment = await _context.Payments
            .Include(p => p.Membership).ThenInclude(m => m.Plan)
            .Include(p => p.Membership).ThenInclude(m => m.Branch)
            .Include(p => p.Membership).ThenInclude(m => m.Member).ThenInclude(mem => mem.User)
            .FirstOrDefaultAsync(p => p.GatewayTxnCode == appTransId, ct);

        if (payment == null)
        {
            return new PaymentVerificationResult
            {
                Success = false,
                Status = "NotFound",
                Provider = "ZaloPay",
                VerifiedBy = "ZaloPay Sandbox API /v2/query (HMAC-SHA256)",
                TransactionCode = appTransId,
                Message = "Không tìm thấy giao dịch ZaloPay tương ứng trong hệ thống.",
                ErrorMessage = "Payment transaction not found."
            };
        }

        var (returnCode, subCode, retMsg, zpTransId, paidAmount) = await walletStrategy.QueryZaloPayOrderAsync(appTransId, ct);

        if (returnCode == 1 && paidAmount.HasValue && paidAmount.Value > 0 && paidAmount.Value != (long)payment.Amount)
        {
            return new PaymentVerificationResult
            {
                Success = false,
                Status = "InvalidAmount",
                Provider = "ZaloPay",
                VerifiedBy = "ZaloPay Sandbox API /v2/query (HMAC-SHA256)",
                TransactionCode = payment.GatewayTxnCode,
                GatewayTransactionNo = zpTransId,
                Amount = payment.Amount,
                PlanName = payment.Membership.Plan.Name,
                MembershipId = payment.MembershipId,
                MembershipStatus = payment.Membership.Status.ToString(),
                Message = "Số tiền xác thực từ ZaloPay không khớp với giá trị đơn hàng.",
                ErrorMessage = "ZaloPay amount mismatch."
            };
        }

        if (returnCode == 3)
        {
            return new PaymentVerificationResult
            {
                Success = false,
                Status = "Pending",
                Provider = "ZaloPay",
                VerifiedBy = "ZaloPay Sandbox API /v2/query (HMAC-SHA256)",
                TransactionCode = payment.GatewayTxnCode,
                GatewayTransactionNo = zpTransId,
                Amount = payment.Amount,
                PlanName = payment.Membership.Plan.Name,
                MembershipId = payment.MembershipId,
                MembershipStatus = payment.Membership.Status.ToString(),
                Message = $"Giao dịch đang chờ xác nhận trên ZaloPay ({retMsg})."
            };
        }

        Guid? notifyUserId = null;
        string? notifyTitle = null;
        string? notifyContent = null;

        await using (var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            await _context.Entry(payment).ReloadAsync(ct);
            await _context.Entry(payment.Membership).ReloadAsync(ct);

            if (returnCode == 1)
            {
                if (payment.Status != PaymentStatus.Completed)
                {
                    (notifyUserId, notifyTitle, notifyContent) = await CompletePaymentAndActivateMembershipAsync(payment, ct);
                }
            }
            else if (payment.Status == PaymentStatus.Pending)
            {
                payment.Status = PaymentStatus.Failed;
                payment.FailureReason = $"ZaloPay xác nhận giao dịch thất bại hoặc đã hủy (code: {returnCode}, sub: {subCode} - {retMsg}).";
                await _context.SaveChangesAsync(ct);
            }

            await tx.CommitAsync(ct);
        }

        if (_realtimeNotifier != null && notifyUserId.HasValue && notifyTitle != null)
        {
            await _realtimeNotifier.NotifyUsersAsync(new[] { notifyUserId.Value }, notifyTitle, notifyContent, ct);
        }

        if (returnCode == 1)
        {
            return new PaymentVerificationResult
            {
                Success = true,
                Status = "Completed",
                Provider = "ZaloPay",
                VerifiedBy = "ZaloPay Sandbox API /v2/query (HMAC-SHA256)",
                TransactionCode = payment.GatewayTxnCode,
                GatewayTransactionNo = zpTransId,
                Amount = payment.Amount,
                PlanName = payment.Membership.Plan.Name,
                MembershipId = payment.MembershipId,
                MembershipStatus = payment.Membership.Status.ToString(),
                PaidAt = Utc(payment.PaidAt),
                Message = "Máy chủ ZaloPay Sandbox đã đối soát và xác nhận thanh toán thành công."
            };
        }

        return new PaymentVerificationResult
        {
            Success = false,
            Status = "Failed",
            Provider = "ZaloPay",
            VerifiedBy = "ZaloPay Sandbox API /v2/query (HMAC-SHA256)",
            TransactionCode = payment.GatewayTxnCode,
            GatewayTransactionNo = zpTransId,
            Amount = payment.Amount,
            PlanName = payment.Membership.Plan.Name,
            MembershipId = payment.MembershipId,
            MembershipStatus = payment.Membership.Status.ToString(),
            Message = payment.FailureReason ?? "Thanh toán ZaloPay không thành công.",
            ErrorMessage = payment.FailureReason
        };
    }

    public async Task<bool> HandleZaloPayCallbackAsync(string data, string mac, CancellationToken ct = default)
    {
        var walletStrategy = _strategies.OfType<WalletPaymentStrategy>().FirstOrDefault();
        if (walletStrategy == null || string.IsNullOrWhiteSpace(data) || string.IsNullOrWhiteSpace(mac))
            return false;

        if (!walletStrategy.VerifyZaloPayCallbackMac(data, mac))
            return false;

        using var doc = JsonDocument.Parse(data);
        if (!doc.RootElement.TryGetProperty("app_trans_id", out var transEl))
            return false;

        var appTransId = transEl.GetString();
        if (string.IsNullOrWhiteSpace(appTransId))
            return false;

        long? cbAmount = null;
        if (doc.RootElement.TryGetProperty("amount", out var amtEl) && amtEl.TryGetInt64(out var parsedAmt))
        {
            cbAmount = parsedAmt;
        }

        Guid? notifyUserId = null;
        string? notifyTitle = null;
        string? notifyContent = null;

        await using (var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            var payment = await _context.Payments
                .Include(p => p.Membership).ThenInclude(m => m.Plan)
                .Include(p => p.Membership).ThenInclude(m => m.Branch)
                .Include(p => p.Membership).ThenInclude(m => m.Member).ThenInclude(mem => mem.User)
                .FirstOrDefaultAsync(p => p.GatewayTxnCode == appTransId, ct);

            if (payment == null)
                return false;

            if (cbAmount.HasValue && cbAmount.Value != (long)payment.Amount)
                return false;

            if (payment.Status != PaymentStatus.Completed)
            {
                (notifyUserId, notifyTitle, notifyContent) = await CompletePaymentAndActivateMembershipAsync(payment, ct);
            }

            await tx.CommitAsync(ct);
        }

        if (_realtimeNotifier != null && notifyUserId.HasValue && notifyTitle != null)
        {
            await _realtimeNotifier.NotifyUsersAsync(new[] { notifyUserId.Value }, notifyTitle, notifyContent, ct);
        }

        return true;
    }

    private async Task<(Guid? UserId, string? Title, string? Content)> CompletePaymentAndActivateMembershipAsync(Payment payment, CancellationToken ct)
    {
        if (payment.Status == PaymentStatus.Completed && payment.Membership?.Status == MembershipStatus.Active)
        {
            return (null, null, null);
        }

        var now = DateTime.UtcNow;
        var todayVn = now.Add(VietnamOffset).Date;

        payment.Status = PaymentStatus.Completed;
        payment.PaidAt = now;
        payment.FailureReason = null;

        var membership = payment.Membership!;
        var isPtTarget = IsPtPlan(membership.Plan?.PlanType);

        var otherMemberships = await _context.Memberships
            .Include(m => m.Plan)
            .Where(m => m.MemberId == membership.MemberId && m.Id != membership.Id)
            .ToListAsync(ct);

        if (membership.Status == MembershipStatus.Pending && membership.Plan != null)
        {
            var durationDays = Math.Max(1, membership.Plan.DurationDays);
            if (!isPtTarget)
            {
                var latestValidGym = otherMemberships
                    .Where(m => (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen)
                                && ToVietnamDateOrDate(m.EndDate) >= todayVn
                                && m.Plan != null
                                && !IsPtPlan(m.Plan.PlanType))
                    .OrderByDescending(m => m.EndDate)
                    .FirstOrDefault();

                if (latestValidGym != null)
                {
                    membership.RenewedFromId = latestValidGym.Id;
                    var start = ToVietnamDateOrDate(latestValidGym.EndDate).AddDays(1);
                    membership.StartDate = DateTime.SpecifyKind(start, DateTimeKind.Utc);
                    membership.EndDate = DateTime.SpecifyKind(start.AddDays(durationDays), DateTimeKind.Utc);
                }
                else if (ToVietnamDateOrDate(membership.StartDate) < todayVn)
                {
                    membership.StartDate = DateTime.SpecifyKind(todayVn, DateTimeKind.Utc);
                    membership.EndDate = DateTime.SpecifyKind(todayVn.AddDays(durationDays), DateTimeKind.Utc);
                }
            }
            else if (ToVietnamDateOrDate(membership.StartDate) < todayVn)
            {
                membership.StartDate = DateTime.SpecifyKind(todayVn, DateTimeKind.Utc);
                membership.EndDate = DateTime.SpecifyKind(todayVn.AddDays(durationDays), DateTimeKind.Utc);
            }
        }

        membership.Status = MembershipStatus.Active;
        if (membership.Plan != null && membership.RemainingSessions < membership.Plan.PtSessions)
        {
            membership.RemainingSessions = membership.Plan.PtSessions;
        }

        var stalePendings = otherMemberships
            .Where(m => m.Status == MembershipStatus.Pending
                        && (isPtTarget ? IsPtPlan(m.Plan?.PlanType) : !IsPtPlan(m.Plan?.PlanType)))
            .ToList();

        foreach (var stale in stalePendings)
        {
            stale.Status = MembershipStatus.Cancelled;
        }

        Guid? notifyUserId = null;
        string? notifyTitle = null;
        string? notifyContent = null;
        if (membership.Member?.UserId != null)
        {
            var actionText = isPtTarget
                ? "Mua gói PT"
                : membership.RenewedFromId.HasValue
                    ? "Gia hạn gói hội viên"
                    : "Đăng ký gói hội viên";

            notifyUserId = membership.Member.UserId;
            notifyTitle = $"{actionText} thành công";
            notifyContent = $"Giao dịch {payment.Method} ({payment.GatewayTxnCode}) đã được xác thực. Gói {membership.Plan?.Name} đã kích hoạt đến {membership.EndDate:dd/MM/yyyy}.";

            _context.Notifications.Add(new Notification
            {
                UserId = membership.Member.UserId,
                Type = "PAYMENT_SUCCESS",
                Title = notifyTitle,
                Content = notifyContent,
                RefType = "Membership",
                RefId = membership.Id,
                IsRead = false,
                CreatedAt = now
            });
        }

        await _context.SaveChangesAsync(ct);
        return (notifyUserId, notifyTitle, notifyContent);
    }

    private static bool IsPtPlan(string? planType) =>
        !string.IsNullOrWhiteSpace(planType)
        && (planType.Equals("PT", StringComparison.OrdinalIgnoreCase)
            || planType.Equals("PT_PACKAGE", StringComparison.OrdinalIgnoreCase));

    private static DateTime ToVietnamDateOrDate(DateTime dt) =>
        dt.TimeOfDay == TimeSpan.Zero ? dt.Date : Utc(dt).Add(VietnamOffset).Date;

    private static DateTime Utc(DateTime dt) =>
        dt.Kind == DateTimeKind.Utc
            ? dt
            : dt.Kind == DateTimeKind.Local
                ? dt.ToUniversalTime()
                : DateTime.SpecifyKind(dt, DateTimeKind.Utc);

    private static DateTime? Utc(DateTime? dt) => dt.HasValue ? Utc(dt.Value) : null;

    private static PaymentDto MapPaymentDto(Payment p)
    {
        var plan = p.Membership?.Plan;
        var isPt = IsPtPlan(plan?.PlanType);
        var isRenewal = p.Membership?.RenewedFromId.HasValue ?? false;
        var descPrefix = isPt ? "Mua gói PT" : isRenewal ? "Gia hạn gói" : "Mua gói";

        return new PaymentDto
        {
            Id = p.Id,
            MembershipId = p.MembershipId,
            MemberId = p.Membership?.MemberId ?? Guid.Empty,
            MemberName = p.Membership?.Member?.User?.FullName ?? string.Empty,
            PlanId = p.Membership?.PlanId ?? Guid.Empty,
            PlanName = plan?.Name ?? string.Empty,
            PlanType = isPt ? "PT" : "MEMBERSHIP",
            BranchId = p.Membership?.BranchId,
            BranchName = p.Membership?.Branch?.Name,
            Description = plan != null ? $"{descPrefix}: {plan.Name}" : "Thanh toán gói tập",
            Amount = p.Amount,
            Method = p.Method,
            Status = p.Status.ToString(),
            GatewayTxnCode = p.GatewayTxnCode,
            CreatedAt = Utc(p.CreatedAt),
            PaidAt = Utc(p.PaidAt)
        };
    }
}
