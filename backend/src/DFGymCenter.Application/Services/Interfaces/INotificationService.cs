using DFGymCenter.Application.DTOs.Notification;

namespace DFGymCenter.Application.Services.Interfaces;

public interface INotificationService
{
    /// <summary>Lấy danh sách thông báo của người dùng (lọc chưa đọc nếu cần).</summary>
    Task<IEnumerable<NotificationDto>> GetUserNotificationsAsync(Guid userId, bool unreadOnly = false, CancellationToken cancellationToken = default);
    /// <summary>Đếm số thông báo chưa đọc của người dùng.</summary>
    Task<int> GetUnreadCountAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Đánh dấu một thông báo là đã đọc.</summary>
    Task<bool> MarkAsReadAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Đánh dấu toàn bộ thông báo của người dùng là đã đọc.</summary>
    Task MarkAllAsReadAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Xóa toàn bộ thông báo của người dùng.</summary>
    Task DeleteAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Gửi thông báo tới một người dùng và đẩy sự kiện realtime qua SignalR.</summary>
    Task SendAsync(
        Guid userId,
        string type,
        string title,
        string content,
        string? refType = null,
        Guid? refId = null,
        CancellationToken ct = default);

    /// <summary>Gửi thông báo hàng loạt tới nhiều người dùng.</summary>
    Task SendBatchAsync(
        IEnumerable<Guid> userIds,
        string type,
        string title,
        string content,
        string? refType = null,
        Guid? refId = null,
        CancellationToken ct = default);

    /// <summary>Kiểm tra xem thông báo cùng loại/đối tượng đã được gửi trong khoảng thời gian gần đây chưa.</summary>
    Task<bool> ExistsRecentAsync(
        Guid userId,
        string type,
        string refType,
        Guid refId,
        TimeSpan window,
        CancellationToken ct = default);
}
