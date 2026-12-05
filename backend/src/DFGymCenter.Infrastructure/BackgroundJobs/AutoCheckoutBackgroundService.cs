using DFGymCenter.Application.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DFGymCenter.Infrastructure.BackgroundJobs;

/// <summary>
/// Tác vụ nền định kỳ kiểm tra & tự động check-out các lượt chưa đóng khi quá AUTO_CHECKOUT_TIME (mặc định 22:30) hoặc qua ngày.
/// </summary>
public class AutoCheckoutBackgroundService : ScopedPeriodicBackgroundService
{
    public AutoCheckoutBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<AutoCheckoutBackgroundService> logger)
        : base(scopeFactory, logger, TimeSpan.FromMinutes(10), nameof(AutoCheckoutBackgroundService))
    {
    }

    protected override async Task ExecuteScopedAsync(IServiceProvider serviceProvider, CancellationToken stoppingToken)
    {
        var checkinService = serviceProvider.GetRequiredService<ICheckinService>();
        await checkinService.AutoCheckoutExpiredSessionsAsync(stoppingToken);
    }
}
