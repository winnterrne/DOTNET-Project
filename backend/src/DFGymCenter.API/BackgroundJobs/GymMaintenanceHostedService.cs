using DFGymCenter.Infrastructure.BackgroundJobs;

namespace DFGymCenter.API.BackgroundJobs;

public class GymMaintenanceHostedService : BackgroundService
{
    private readonly IGymMaintenanceRunner _runner;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    public GymMaintenanceHostedService(IGymMaintenanceRunner runner)
    {
        _runner = runner;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await _runner.RunCycleAsync(stoppingToken);

        using var timer = new PeriodicTimer(Interval);
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            await _runner.RunCycleAsync(stoppingToken);
        }
    }
}
