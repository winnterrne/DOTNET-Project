using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using INotificationService = DFGymCenter.Application.Services.Interfaces.INotificationService;

namespace DFGymCenter.Infrastructure.BackgroundJobs;

public interface IGymMaintenanceRunner
{
    Task RunCycleAsync(CancellationToken ct = default);
}

/// <summary>
/// Thực thi chu kỳ bảo trì idempotent:
/// (1) Chuyển Payments PENDING quá PAYMENT_TIMEOUT_MINUTES -> FAILED;
/// (2) Đồng bộ trạng thái Memberships (EXPIRED, FROZEN từ FreezeRequests APPROVED);
/// (3) Nhắc gói sắp hết hạn (EXPIRY_REMINDER_DAYS) & gói PT sắp hết buổi (LOW_PT_SESSIONS_THRESHOLD).
/// </summary>
public class GymMaintenanceRunner : IGymMaintenanceRunner
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<GymMaintenanceRunner> _logger;

    public GymMaintenanceRunner(IServiceScopeFactory scopeFactory, ILogger<GymMaintenanceRunner> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task RunCycleAsync(CancellationToken ct = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var paymentRepo = scope.ServiceProvider.GetRequiredService<IPaymentRepository>();
            var settingService = scope.ServiceProvider.GetRequiredService<ISystemSettingService>();
            var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();

            var now = DateTime.UtcNow;

            await ExpirePendingPaymentsAsync(context, paymentRepo, settingService, now, ct);
            await SyncMembershipStatusesAsync(context, now, ct);
            await SendRemindersAsync(context, settingService, notificationService, now, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi trong GymMaintenanceRunner.");
        }
    }

    private static async Task ExpirePendingPaymentsAsync(
        IAppDbContext context,
        IPaymentRepository paymentRepo,
        ISystemSettingService settingService,
        DateTime now,
        CancellationToken ct)
    {
        var timeoutMinutes = await settingService.GetIntAsync("PAYMENT_TIMEOUT_MINUTES", 15, null, ct);
        var cutoff = now.AddMinutes(-timeoutMinutes);

        var expiredPayments = await paymentRepo.GetPendingExpiredBeforeAsync(cutoff, ct);
        if (expiredPayments.Count == 0) return;

        foreach (var payment in expiredPayments)
        {
            payment.Status = PaymentStatus.Failed;
        }

        await context.SaveChangesAsync(ct);
    }

    private static async Task SyncMembershipStatusesAsync(IAppDbContext context, DateTime now, CancellationToken ct)
    {
        var expiredMemberships = await context.Memberships
            .Where(m => (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
                        m.EndDate < now)
            .ToListAsync(ct);

        foreach (var m in expiredMemberships)
        {
            m.Status = MembershipStatus.Expired;
        }

        var inDateMemberships = await context.Memberships
            .Include(m => m.FreezeRequests)
            .Where(m => (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
                        m.EndDate >= now)
            .ToListAsync(ct);

        foreach (var m in inDateMemberships)
        {
            var isFrozenNow = m.FreezeRequests.Any(fr =>
                fr.Status == FreezeRequestStatus.Approved &&
                fr.FromDate <= now && now <= fr.ToDate);

            if (isFrozenNow && m.Status != MembershipStatus.Frozen)
                m.Status = MembershipStatus.Frozen;
            else if (!isFrozenNow && m.Status == MembershipStatus.Frozen)
                m.Status = MembershipStatus.Active;
        }

        if (expiredMemberships.Count > 0 || inDateMemberships.Count > 0)
        {
            await context.SaveChangesAsync(ct);
        }
    }

    private static async Task SendRemindersAsync(
        IAppDbContext context,
        ISystemSettingService settingService,
        INotificationService notificationService,
        DateTime now,
        CancellationToken ct)
    {
        var expiryDays = await settingService.GetIntAsync("EXPIRY_REMINDER_DAYS", 7, null, ct);
        var lowPtThreshold = await settingService.GetIntAsync("LOW_PT_SESSIONS_THRESHOLD", 2, null, ct);
        var expiryCutoff = now.AddDays(expiryDays);
        var reminderWindow = TimeSpan.FromHours(24);

        var activeMemberships = await context.Memberships
            .AsNoTracking()
            .Include(m => m.Plan)
            .Include(m => m.Member)
            .Where(m => m.Status == MembershipStatus.Active && m.EndDate > now)
            .ToListAsync(ct);

        foreach (var m in activeMemberships)
        {
            if (m.EndDate <= expiryCutoff)
            {
                var alreadyNotified = await notificationService.ExistsRecentAsync(
                    m.Member.UserId, "EXPIRY_REMINDER", "Membership", m.Id, reminderWindow, ct);

                if (!alreadyNotified)
                {
                    var daysLeft = Math.Max(1, (int)Math.Ceiling((m.EndDate - now).TotalDays));
                    await notificationService.SendAsync(
                        m.Member.UserId,
                        "EXPIRY_REMINDER",
                        "Gói tập sắp hết hạn",
                        $"Gói {m.Plan.Name} của bạn sẽ hết hạn sau {daysLeft} ngày ({m.EndDate:dd/MM/yyyy}).",
                        "Membership",
                        m.Id,
                        ct);
                }
            }

            if ((m.Plan.PlanType == "PT" || m.Plan.PlanType == "PT_PACKAGE") && m.RemainingSessions > 0 && m.RemainingSessions <= lowPtThreshold)
            {
                var alreadyNotified = await notificationService.ExistsRecentAsync(
                    m.Member.UserId, "LOW_PT_SESSIONS", "Membership", m.Id, reminderWindow, ct);

                if (!alreadyNotified)
                {
                    await notificationService.SendAsync(
                        m.Member.UserId,
                        "LOW_PT_SESSIONS",
                        "Gói PT sắp hết buổi",
                        $"Gói {m.Plan.Name} của bạn chỉ còn {m.RemainingSessions} buổi tập PT.",
                        "Membership",
                        m.Id,
                        ct);
                }
            }
        }
    }
}
