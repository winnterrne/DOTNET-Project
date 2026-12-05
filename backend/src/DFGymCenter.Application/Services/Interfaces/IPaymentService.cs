using DFGymCenter.Application.DTOs;
using DFGymCenter.Domain.Enums;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IPaymentService
{
    Task<CreatePaymentResultDto> CreatePaymentAsync(Guid memberId, CreatePaymentDto dto, CancellationToken ct = default);
    Task<PaymentCallbackResultDto> ProcessCallbackAsync(IDictionary<string, string> queryParams, CancellationToken ct = default);
    Task<CreatePaymentResultDto> RetryPaymentAsync(Guid memberId, Guid paymentId, CancellationToken ct = default);
    Task<List<PaymentDto>> GetMyPaymentsAsync(Guid memberId, CancellationToken ct = default);
    Task<IReadOnlyList<PaymentDto>> GetMyPaymentsByUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<List<PaymentDto>> GetAllPaymentsAsync(Guid? branchId = null, PaymentStatus? status = null, CancellationToken ct = default);
}
