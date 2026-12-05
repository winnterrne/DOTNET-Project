using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs.Notification;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

using INotificationService = DFGymCenter.Application.Services.Interfaces.INotificationService;

namespace DFGymCenter.Application.Services.Implementations;

public class NotificationService : INotificationService
{
    private readonly INotificationRepository _notificationRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAppDbContext _context;
    private readonly IRealtimeNotifier _realtimeNotifier;

    public NotificationService(
        INotificationRepository notificationRepository,
        IUnitOfWork unitOfWork,
        IAppDbContext context,
        IRealtimeNotifier realtimeNotifier)
    {
        _notificationRepository = notificationRepository;
        _unitOfWork = unitOfWork;
        _context = context;
        _realtimeNotifier = realtimeNotifier;
    }

    public async Task<IEnumerable<NotificationDto>> GetUserNotificationsAsync(
        Guid userId,
        bool unreadOnly = false,
        CancellationToken cancellationToken = default)
    {
        var list = await _notificationRepository.GetByUserIdAsync(userId, unreadOnly, cancellationToken);
        return list.Select(n => new NotificationDto(
            n.Id,
            n.UserId,
            n.Type,
            n.Title,
            n.Content,
            n.IsRead,
            SchedulingHelpers.Utc(n.CreatedAt),
            n.RefType,
            n.RefId
        ));
    }

    public async Task<int> GetUnreadCountAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _notificationRepository.CountUnreadByUserIdAsync(userId, cancellationToken);
    }

    public async Task<bool> MarkAsReadAsync(Guid id, Guid userId, CancellationToken cancellationToken = default)
    {
        var item = await _notificationRepository.GetByIdAndUserIdAsync(id, userId, cancellationToken);
        if (item == null) return false;

        if (!item.IsRead)
        {
            item.IsRead = true;
            _notificationRepository.Update(item);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    public async Task MarkAllAsReadAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var unreadList = await _notificationRepository.GetUnreadByUserIdTrackedAsync(userId, cancellationToken);
        if (unreadList.Count == 0) return;

        foreach (var n in unreadList)
        {
            n.IsRead = true;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var list = await _notificationRepository.GetAllByUserIdTrackedAsync(userId, cancellationToken);
        if (list.Count == 0) return;

        _notificationRepository.DeleteRange(list);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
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
        var notification = SchedulingHelpers.BuildNotification(userId, type, title, content, refType, refId);
        await _notificationRepository.AddAsync(notification, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await _realtimeNotifier.NotifyUsersAsync(new[] { userId }, title, content, ct);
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
        foreach (var uid in distinctUsers)
        {
            await _notificationRepository.AddAsync(new Notification
            {
                UserId = uid,
                Type = type,
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAt = now,
                RefType = refType,
                RefId = refId
            }, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        await _realtimeNotifier.NotifyUsersAsync(distinctUsers, title, content, ct);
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
