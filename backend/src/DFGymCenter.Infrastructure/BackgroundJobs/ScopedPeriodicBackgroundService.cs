using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DFGymCenter.Infrastructure.BackgroundJobs;

public abstract class ScopedPeriodicBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger _logger;
    private readonly TimeSpan _interval;
    private readonly string _jobName;

    protected ScopedPeriodicBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger logger,
        TimeSpan interval,
        string jobName)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _interval = interval;
        _jobName = jobName;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("{JobName} đã khởi động (chu kỳ: {Interval}).", _jobName, _interval);

        // Chạy ngay lần đầu khi khởi động, sau đó lặp theo chu kỳ
        await RunSafelyAsync(stoppingToken);

        using var timer = new PeriodicTimer(_interval);
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunSafelyAsync(stoppingToken);
        }
    }

    private async Task RunSafelyAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            await ExecuteScopedAsync(scope.ServiceProvider, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Bỏ qua khi ứng dụng đang shutdown
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "{JobName} gặp lỗi trong quá trình thực thi.", _jobName);
        }
    }

    protected abstract Task ExecuteScopedAsync(IServiceProvider serviceProvider, CancellationToken stoppingToken);
}
