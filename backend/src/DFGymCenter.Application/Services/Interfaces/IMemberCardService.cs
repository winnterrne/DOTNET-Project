using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IMemberCardService
{
    /// <summary>Lấy thông tin thẻ điện tử QR/Barcode hiện tại của hội viên.</summary>
    Task<MemberCardDto> GetMyCardAsync(Guid currentUserId, string currentUserRole = "MEMBER", CancellationToken cancellationToken = default);
    /// <summary>Tra cứu danh sách thẻ hội viên theo tìm kiếm và trạng thái.</summary>
    Task<IReadOnlyList<MemberCardDto>> GetCardsAsync(
        Guid? memberId = null,
        string? search = null,
        string? status = null,
        CancellationToken cancellationToken = default);
    /// <summary>Cấp thẻ mới cho hội viên (tự động vô hiệu hóa thẻ cũ đang dùng).</summary>
    Task<MemberCardDto> IssueCardAsync(IssueCardRequest request, CancellationToken cancellationToken = default);
    /// <summary>Cập nhật trạng thái thẻ (khóa, mở khóa hoặc báo mất vĩnh viễn LOST).</summary>
    Task<MemberCardDto> UpdateCardStatusAsync(
        Guid cardId,
        UpdateCardStatusRequest request,
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default);
}
