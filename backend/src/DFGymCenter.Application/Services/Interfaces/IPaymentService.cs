using DFGymCenter.Application.DTOs;
using DFGymCenter.Domain.Enums;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IPaymentService
{
    /// <summary>Tạo mới giao dịch thanh toán và sinh URL cổng thanh toán.</summary>
    Task<CreatePaymentResultDto> CreatePaymentAsync(Guid memberId, CreatePaymentDto dto, CancellationToken ct = default);
    /// <summary>Xử lý callback xác thực thanh toán từ cổng thanh toán.</summary>
    Task<PaymentCallbackResultDto> ProcessCallbackAsync(IDictionary<string, string> queryParams, CancellationToken ct = default);
    /// <summary>Thử thanh toán lại cho giao dịch thất bại hoặc chờ xác nhận.</summary>
    Task<CreatePaymentResultDto> RetryPaymentAsync(Guid memberId, Guid paymentId, CancellationToken ct = default);
    /// <summary>Lấy danh sách giao dịch thanh toán theo MemberId.</summary>
    Task<List<PaymentDto>> GetMyPaymentsAsync(Guid memberId, CancellationToken ct = default);
    /// <summary>Lấy lịch sử giao dịch thanh toán của hội viên theo UserId.</summary>
    Task<IReadOnlyList<PaymentDto>> GetMyPaymentsByUserAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Tra cứu toàn bộ giao dịch thanh toán toàn chuỗi theo chi nhánh và trạng thái.</summary>
    Task<List<PaymentDto>> GetAllPaymentsAsync(Guid? branchId = null, PaymentStatus? status = null, CancellationToken ct = default);
}
