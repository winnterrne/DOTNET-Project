using DFGymCenter.Application.DTOs.Notification;

namespace DFGymCenter.Application.Services.Interfaces;

public interface INotificationService
{
    Task<IEnumerable<NotificationDto>> GetUserNotificationsAsync(Guid userId, bool unreadOnly = false, CancellationToken cancellationToken = default);
    Task<int> GetUnreadCountAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> MarkAsReadAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);
    Task MarkAllAsReadAsync(Guid userId, CancellationToken cancellationToken = default);
    Task DeleteAllAsync(Guid userId, CancellationToken cancellationToken = default);

    Task SendAsync(
        Guid userId,
        string type,
        string title,
        string content,
        string? refType = null,
        Guid? refId = null,
        CancellationToken ct = default);

    Task SendBatchAsync(
        IEnumerable<Guid> userIds,
        string type,
        string title,
        string content,
        string? refType = null,
        Guid? refId = null,
        CancellationToken ct = default);

    Task<bool> ExistsRecentAsync(
        Guid userId,
        string type,
        string refType,
        Guid refId,
        TimeSpan window,
        CancellationToken ct = default);
}
