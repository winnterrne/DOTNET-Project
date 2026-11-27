using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;

namespace DFGymCenter.Domain.Interfaces;

public interface IPaymentRepository : IGenericRepository<Payment>
{
    Task<Payment?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default);
    Task<List<Payment>> GetByMemberIdAsync(Guid memberId, CancellationToken ct = default);
    Task<List<Payment>> GetAllWithDetailsAsync(Guid? branchId = null, PaymentStatus? status = null, CancellationToken ct = default);
    Task<List<Payment>> GetPendingByMembershipIdAsync(Guid membershipId, CancellationToken ct = default);
    Task<bool> HasCompletedPaymentForMembershipAsync(Guid membershipId, CancellationToken ct = default);
    Task<List<Payment>> GetPendingExpiredBeforeAsync(DateTime cutoffUtc, CancellationToken ct = default);
}
