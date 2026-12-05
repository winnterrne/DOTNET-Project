namespace DFGymCenter.Application.Services.Interfaces;

public interface IBackgroundJobService
{
    Task<int> ProcessWaitlistCutoffAsync(CancellationToken cancellationToken = default);
    Task<int> ProcessBookingRemindersAsync(CancellationToken cancellationToken = default);
    Task<int> GenerateWeeklyClassSessionsAsync(CancellationToken cancellationToken = default);
}
