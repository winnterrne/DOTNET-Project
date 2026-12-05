using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;

namespace DFGymCenter.Application.Services.Implementations;

public class NotificationService : INotificationService
{
    private readonly INotificationRepository _notificationRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRealtimeNotifier? _realtimeNotifier;

    public NotificationService(
        INotificationRepository notificationRepository,
        IUnitOfWork unitOfWork,
        IRealtimeNotifier? realtimeNotifier = null)
    {
        _notificationRepository = notificationRepository;
        _unitOfWork = unitOfWork;
        _realtimeNotifier = realtimeNotifier;
    }

    public async Task<IEnumerable<NotificationDto>> GetUserNotificationsAsync(
        Guid userId,
        bool unreadOnly = false,
        CancellationToken ct = default)
    {
        var list = await _notificationRepository.GetByUserIdAsync(userId, unreadOnly, ct);
        return list.Select(n => new NotificationDto(
            n.Id,
            n.UserId,
            n.Type,
            n.Title,
            n.Content,
            n.IsRead,
            n.CreatedAt,
            n.RefType,
            n.RefId
        ));
    }

    public async Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct = default)
    {
        return await _notificationRepository.CountUnreadByUserIdAsync(userId, ct);
    }

    public async Task<bool> MarkAsReadAsync(Guid id, Guid userId, CancellationToken ct = default)
    {
        var item = await _notificationRepository.GetByIdAndUserIdAsync(id, userId, ct);
        if (item == null) return false;

        if (!item.IsRead)
        {
            item.IsRead = true;
            _notificationRepository.Update(item);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        return true;
    }

    public async Task MarkAllAsReadAsync(Guid userId, CancellationToken ct = default)
    {
        var unreadList = await _notificationRepository.GetUnreadByUserIdTrackedAsync(userId, ct);
        if (unreadList.Count == 0) return;

        foreach (var n in unreadList)
        {
            n.IsRead = true;
        }

        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task DeleteAllAsync(Guid userId, CancellationToken ct = default)
    {
        var list = await _notificationRepository.GetAllByUserIdTrackedAsync(userId, ct);
        if (list.Count == 0) return;

        _notificationRepository.DeleteRange(list);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public Task SendAsync(Guid userId, string type, string title, string content, string? refType = null, Guid? refId = null, bool saveChanges = true, CancellationToken ct = default)
    {
        if (userId == Guid.Empty) return Task.CompletedTask;
        return SendManyAsync(
            new[] { userId },
            type,
            title,
            content,
            refType,
            refId,
            saveChanges,
            ct);
    }

    public async Task SendManyAsync(IEnumerable<Guid> userIds, string type, string title, string content, string? refType = null, Guid? refId = null, bool saveChanges = true, CancellationToken ct = default)
    {
        var distinctIds = userIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        if (distinctIds.Count == 0) return;

        var now = DateTime.UtcNow;
        foreach (var uid in distinctIds)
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

        if (saveChanges)
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }

        if (_realtimeNotifier != null)
        {
            await _realtimeNotifier.NotifyUsersAsync(distinctIds, title, content, ct);
        }
    }
}