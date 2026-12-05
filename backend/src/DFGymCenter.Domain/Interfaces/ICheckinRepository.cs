using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;

namespace DFGymCenter.Domain.Interfaces;

public interface ICheckinRepository : IGenericRepository<Checkin>
{
    /// <summary>
    /// Tìm phiên checkin đang mở của hội viên tại 1 chi nhánh
    /// </summary>
    Task<Checkin?> GetOpenCheckinAsync(Guid memberId, Guid branchId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Kiểm tra lượt check in gần nhất của hội viên tại chi nhánh, dùng chống quét đúp trong 30s
    /// </summary>
    Task<Checkin?> GetRecentCheckinAsync(Guid memberId, Guid branchId, DateTime since, CancellationToken cancellationToken = default);
    /// <summary>
    /// Lấy danh sách các phiên đang mở tại một chi nhánh
    /// </summary>
    Task<IReadOnlyList<Checkin>> GetOpenCheckinByBranchAsync(Guid branchId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Đếm số người đang có mặt tại chi nhánh
    /// </summary>
    Task<int> CountOpenCheckinByBranchAsync(Guid branchId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Lấy danh sách các phiên cần tự động check-out tại chi nhánh
    /// </summary>
    Task<IReadOnlyList<Checkin>> GetAutoCheckoutCandidateAsync(Guid branchId, CancellationToken cancellationToken = default);

    Task<Checkin?> GetOpenCheckinByMemberIdAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);
    Task<Checkin?> GetByIdWithDetailsAsync(
        Guid id,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Checkin>> GetActiveCheckinsAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Checkin>> GetHistoryAsync(
        Guid? branchId = null,
        Guid? memberId = null,
        CheckinMethod? method = null,
        DateTime? fromDateUtc = null,
        DateTime? toDateUtc = null,
        string? search = null,
        int take = 200,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Checkin>> GetAllOpenCheckinsWithBranchAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<Guid, DateTime>> GetCheckedInMemberTimesOnDateAsync(
        Guid branchId,
        DateTime fromUtc,
        DateTime toUtc,
        IEnumerable<Guid> memberIds,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Checkin>> GetAllByBranchAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default);
}
