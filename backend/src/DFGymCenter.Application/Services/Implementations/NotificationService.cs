using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using Microsoft.EntityFrameworkCore;

using INotificationService = DFGymCenter.Application.Services.Interfaces.INotificationService;

namespace DFGymCenter.Application.Services.Implementations;

public class NotificationService : INotificationService
{
    private readonly IAppDbContext _context;

    public NotificationService(IAppDbContext context)
    {
        _context = context;
    }

    public async Task SendAsync(
        Guid userId,
        string type,
        string title,
        string content,
        string? refType = null,
        Guid? refId = null,
        CancellationToken ct = default)
    {
        var notification = new Notification
        {
            UserId = userId,
            Type = type,
            Title = title,
            Content = content,
            IsRead = false,
            CreatedAt = DateTime.UtcNow,
            RefType = refType,
            RefId = refId
        };

        _context.Notifications.Add(notification);
        await _context.SaveChangesAsync(ct);
    }

    public async Task SendBatchAsync(
        IEnumerable<Guid> userIds,
        string type,
        string title,
        string content,
        string? refType = null,
        Guid? refId = null,
        CancellationToken ct = default)
    {
        var distinctUsers = userIds.Distinct().ToList();
        if (distinctUsers.Count == 0) return;

        var now = DateTime.UtcNow;
        var notifications = distinctUsers.Select(uid => new Notification
        {
            UserId = uid,
            Type = type,
            Title = title,
            Content = content,
            IsRead = false,
            CreatedAt = now,
            RefType = refType,
            RefId = refId
        });

        _context.Notifications.AddRange(notifications);
        await _context.SaveChangesAsync(ct);
    }

    public async Task<bool> ExistsRecentAsync(
        Guid userId,
        string type,
        string refType,
        Guid refId,
        TimeSpan window,
        CancellationToken ct = default)
    {
        var since = DateTime.UtcNow.Subtract(window);
        return await _context.Notifications.AnyAsync(n =>
            n.UserId == userId &&
            n.Type == type &&
            n.RefType == refType &&
            n.RefId == refId &&
            n.CreatedAt >= since, ct);
    }
}
