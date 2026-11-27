namespace DFGymCenter.Application.Services.Interfaces;

public interface INotificationService
{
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
