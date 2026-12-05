using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Infrastructure.Persistence.Context;

namespace DFGymCenter.Infrastructure.Repositories;

public class NotificationService : INotificationService
{
    private readonly AppDbContext _context;
    private readonly IRealtimeNotifier? _realtimeNotifier;

    public NotificationService(AppDbContext context, IRealtimeNotifier? realtimeNotifier = null)
    {
        _context = context;
        _realtimeNotifier = realtimeNotifier;
    }

    public async Task SendNotificationAsync(Guid userId, string title, string content, string type = "INFO", string? refType = null, Guid? refId = null, CancellationToken cancellationToken = default)
    {
        var notification = new Notification
        {
            UserId = userId,
            Title = title,
            Content = content,
            Type = type,
            RefType = refType,
            RefId = refId,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        await _context.Notifications.AddAsync(notification, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        if (_realtimeNotifier != null)
        {
            await _realtimeNotifier.NotifyUsersAsync(new[] { userId }, title, content, cancellationToken);
        }
    }

    public async Task SendBulkNotificationAsync(IEnumerable<Guid> userIds, string title, string content, string type = "INFO", string? refType = null, Guid? refId = null, CancellationToken cancellationToken = default)
    {
        var distinctUserIds = userIds.Distinct().ToList();
        if (!distinctUserIds.Any())
        {
            return;
        }

        var notifications = distinctUserIds.Select(userId => new Notification
        {
            UserId = userId,
            Title = title,
            Content = content,
            Type = type,
            RefType = refType,
            RefId = refId,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        }).ToList();

        await _context.Notifications.AddRangeAsync(notifications, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        if (_realtimeNotifier != null)
        {
            await _realtimeNotifier.NotifyUsersAsync(distinctUserIds, title, content, cancellationToken);
        }
    }
}

