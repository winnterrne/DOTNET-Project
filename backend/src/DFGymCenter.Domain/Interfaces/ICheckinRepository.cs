using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface ICheckinRepository : IGenericRepository<Checkin>
{
    /// <sumary>
    /// Tìm phiên checkin đang mở của hội viên tại 1 chi nhánh
    /// </sumary>
    Task<Checkin?> GetOpenCheckinAsync(Guid memberId, Guid branchId, CancellationToken cancellationToken = default);
    /// <sumary>
    /// Kiểm tra lượt check in gần nhất của hội viên tại chi nhánh, dùng chống quét đúp trong 30s
    /// </sumary>
    Task<Checkin?> GetRecentCheckinAsync(Guid memberId,Guid branchId, DateTime since, CancellationToken cancellationToken = default);
    /// <sumary>
    /// Lấy danh sách các phiên đang mở tại một chi nhánh
    /// </sumary>
    Task<IReadOnlyList<Checkin>> GetOpenCheckinByBranchAsync(Guid branchId, CancellationToken cancellationToken = default);
    /// <sumary>
    /// Đếm số người đang có mặt tại chi nhánh 
    /// </sumary>
    Task<int> CountOpenCheckinByBranchAsync(Guid branchId, CancellationToken cancellationToken = default);
    /// <sumary>
    /// Đếm số người đang có mặt tại chi nhánh 
    /// </sumary>
    Task<IReadOnlyList<Checkin>> GetAutoCheckoutCandidateAsync(Guid branchId, CancellationToken cancellationToken = default);
}
