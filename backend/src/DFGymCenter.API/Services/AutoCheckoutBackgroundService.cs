using DFGymCenter.Application.Services.Interfaces;

namespace DFGymCenter.API.Services;

/// <summary>
/// Background job định kỳ mỗi 10 phút kiểm tra và tự động check-out các lượt đã quá giờ đóng cửa chi nhánh.
/// </summary>
public class AutoCheckoutBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AutoCheckoutBackgroundService> _logger;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

    public AutoCheckoutBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<AutoCheckoutBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var checkinService = scope.ServiceProvider.GetRequiredService<ICheckinService>();
                var closedCount = await checkinService.AutoCheckoutExpiredSessionsAsync(stoppingToken);
                if (closedCount > 0)
                {
                    _logger.LogInformation("AutoCheckoutBackgroundService đã tự động check-out {Count} lượt quá giờ đóng cửa.", closedCount);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi chạy tác vụ nền tự động check-out cuối ngày.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
