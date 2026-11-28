using DFGymCenter.Application.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DFGymCenter.Infrastructure.BackgroundJobs;

public class WeeklySessionGeneratorBackgroundService : ScopedPeriodicBackgroundService
{
    public WeeklySessionGeneratorBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<WeeklySessionGeneratorBackgroundService> logger)
        : base(scopeFactory, logger, TimeSpan.FromDays(7), nameof(WeeklySessionGeneratorBackgroundService))
    {
    }

    protected override async Task ExecuteScopedAsync(IServiceProvider serviceProvider, CancellationToken stoppingToken)
    {
        var jobService = serviceProvider.GetRequiredService<IBackgroundJobService>();
        await jobService.GenerateWeeklyClassSessionsAsync(stoppingToken);
    }
}
