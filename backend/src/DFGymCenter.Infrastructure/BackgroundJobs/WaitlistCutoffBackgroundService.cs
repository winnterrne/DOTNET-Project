using DFGymCenter.Application.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DFGymCenter.Infrastructure.BackgroundJobs;

public class WaitlistCutoffBackgroundService : ScopedPeriodicBackgroundService
{
    public WaitlistCutoffBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<WaitlistCutoffBackgroundService> logger)
        : base(scopeFactory, logger, TimeSpan.FromMinutes(5), nameof(WaitlistCutoffBackgroundService))
    {
    }

    protected override async Task ExecuteScopedAsync(IServiceProvider serviceProvider, CancellationToken stoppingToken)
    {
        var jobService = serviceProvider.GetRequiredService<IBackgroundJobService>();
        await jobService.ProcessWaitlistCutoffAsync(stoppingToken);
    }
}
