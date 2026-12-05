using DFGymCenter.Application.DTOs;
namespace DFGymCenter.Application.Services.Interfaces;

public interface INotificationService
{
    Task<IEnumerable<NotificationDto>> GetUserNotificationsAsync(Guid userId, bool unreadOnly = false, CancellationToken ct = default);
    Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct = default);
    Task<bool> MarkAsReadAsync(Guid id, Guid userId, CancellationToken ct = default);
    Task MarkAllAsReadAsync(Guid userId, CancellationToken ct = default);
    Task DeleteAllAsync(Guid userId, CancellationToken ct = default);
    Task SendAsync(Guid userId, string type, string title, string content, string? refType = null, Guid? refId = null, bool saveChanges = true, CancellationToken ct = default);
    Task SendManyAsync(IEnumerable<Guid> userIds, string type, string title, string content, string? refType = null, Guid? refId = null, bool saveChanges = true, CancellationToken ct = default);
}