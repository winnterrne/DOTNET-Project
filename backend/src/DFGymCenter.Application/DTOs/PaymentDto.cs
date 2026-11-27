using DFGymCenter.Domain.Enums;

namespace DFGymCenter.Application.DTOs;

public record PaymentDto(
    Guid Id,
    Guid MembershipId,
    string PlanName,
    string? BranchName,
    decimal Amount,
    string Method,
    PaymentStatus Status,
    string? GatewayTxnCode,
    DateTime CreatedAt,
    DateTime? PaidAt
);

public record CreatePaymentDto(
    Guid MembershipId,
    string Method // "VNPAY" | "MOMO" | "CASH"
);

public record CreatePaymentResultDto(
    PaymentDto Payment,
    string PaymentUrl
);

public record PaymentCallbackResultDto(
    bool Success,
    string Message,
    Guid PaymentId,
    Guid MembershipId,
    PaymentStatus PaymentStatus,
    MembershipStatus MembershipStatus,
    bool AlreadyProcessed
);
