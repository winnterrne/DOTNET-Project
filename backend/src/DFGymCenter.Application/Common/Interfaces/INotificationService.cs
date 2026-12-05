namespace DFGymCenter.Application.Common.Interfaces;

public interface INotificationService
{
    Task SendNotificationAsync(Guid userId, string title, string content, string type = "INFO", string? refType = null, Guid? refId = null, CancellationToken cancellationToken = default);
    Task SendBulkNotificationAsync(IEnumerable<Guid> userIds, string title, string content, string type = "INFO", string? refType = null, Guid? refId = null, CancellationToken cancellationToken = default);
}

