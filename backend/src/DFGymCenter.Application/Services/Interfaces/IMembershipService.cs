using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IMembershipService
{
    /// <summary>Kiểm tra hội viên có gói còn hiệu lực và không bị Freeze tại ngày chỉ định hay không.</summary>
    Task<bool> IsActiveOnAsync(Guid memberId, DateTime date, CancellationToken ct = default);
    /// <summary>Kiểm tra hội viên có quyền truy cập tại chi nhánh cụ thể vào ngày chỉ định hay không.</summary>
    Task<bool> CanAccessBranchAsync(Guid memberId, Guid branchId, DateTime? date = null, CancellationToken ct = default);
    /// <summary>Đăng ký mua mới gói hội viên.</summary>
    Task<MembershipDto> BuyMembershipAsync(Guid memberId, BuyMembershipDto dto, CancellationToken ct = default);
    /// <summary>Gia hạn nối tiếp gói hội viên.</summary>
    Task<MembershipDto> RenewMembershipAsync(Guid memberId, RenewMembershipDto dto, CancellationToken ct = default);
    /// <summary>Lấy danh sách gói đăng ký theo MemberId.</summary>
    Task<List<MembershipDto>> GetMyMembershipsAsync(Guid memberId, CancellationToken ct = default);

    /// <summary>Lấy danh sách gói hội viên và gói PT của người dùng theo UserId.</summary>
    Task<IReadOnlyList<MembershipDto>> GetMyMembershipsByUserAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Mua mới hoặc gia hạn gói kèm khởi tạo giao dịch thanh toán.</summary>
    Task<(MembershipDto Membership, PaymentDto Payment)> PurchaseAsync(
        Guid userId,
        PurchaseMembershipRequest request,
        string callerRole = "MEMBER",
        CancellationToken cancellationToken = default);
    /// <summary>Thanh toán lại đơn đăng ký gói tập đang ở trạng thái chờ/thất bại.</summary>
    Task<(MembershipDto Membership, PaymentDto Payment)> RetryPaymentAsync(
        Guid userId,
        Guid membershipId,
        RetryPaymentRequest request,
        string callerRole = "MEMBER",
        CancellationToken cancellationToken = default);
}
