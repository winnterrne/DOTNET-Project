using DFGymCenter.Application.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DFGymCenter.Infrastructure.BackgroundJobs;

public class BookingReminderBackgroundService : ScopedPeriodicBackgroundService
{
    public BookingReminderBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<BookingReminderBackgroundService> logger)
        : base(scopeFactory, logger, TimeSpan.FromMinutes(10), nameof(BookingReminderBackgroundService))
    {
    }

    protected override async Task ExecuteScopedAsync(IServiceProvider serviceProvider, CancellationToken stoppingToken)
    {
        var jobService = serviceProvider.GetRequiredService<IBackgroundJobService>();
        await jobService.ProcessBookingRemindersAsync(stoppingToken);
    }
}
