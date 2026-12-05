using DFGymCenter.Application.Services.Interfaces;

namespace DFGymCenter.API.Services;

/// <summary>
/// Background job định kỳ mỗi 5 phút tự hủy các yêu cầu đặt lịch PT còn PENDING khi sát giờ vượt quá thời hạn xác nhận.
/// </summary>
public class PtBookingTimeoutBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PtBookingTimeoutBackgroundService> _logger;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    public PtBookingTimeoutBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<PtBookingTimeoutBackgroundService> logger)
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
                var ptService = scope.ServiceProvider.GetRequiredService<IPersonalTrainerService>();
                var cancelledCount = await ptService.ProcessPendingPtTimeoutsAsync(stoppingToken);
                if (cancelledCount > 0)
                {
                    _logger.LogInformation("PtBookingTimeoutBackgroundService đã tự hủy {Count} yêu cầu PT quá hạn phản hồi.", cancelledCount);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi chạy tác vụ nền kiểm tra quá hạn yêu cầu đặt lịch PT.");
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
