using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;

namespace DFGymCenter.Domain.Interfaces;

public interface IPaymentRepository : IGenericRepository<Payment>
{
    Task<Payment?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default);
    Task<Payment?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default);
    Task<Payment?> GetByGatewayTxnCodeAsync(string gatewayTxnCode, CancellationToken ct = default);
    Task<List<Payment>> GetByMemberIdAsync(Guid memberId, CancellationToken ct = default);
    Task<IReadOnlyList<Payment>> GetByMemberIdWithDetailsAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<List<Payment>> GetAllWithDetailsAsync(Guid? branchId = null, PaymentStatus? status = null, CancellationToken ct = default);
    Task<IReadOnlyList<Payment>> GetAllWithDetailsAsync(Guid? branchId, int take, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Payment>> GetCompletedWithDetailsAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<List<Payment>> GetPendingByMembershipIdAsync(Guid membershipId, CancellationToken ct = default);
    Task<bool> HasCompletedPaymentForMembershipAsync(Guid membershipId, CancellationToken ct = default);
    Task<List<Payment>> GetPendingExpiredBeforeAsync(DateTime cutoffUtc, CancellationToken ct = default);
}
