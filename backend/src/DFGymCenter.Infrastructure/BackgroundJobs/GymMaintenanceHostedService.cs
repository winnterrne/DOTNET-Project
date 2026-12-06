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
        var todayVn = now.AddHours(7).Date;

        var candidateMemberships = await context.Memberships
            .Include(m => m.Plan)
            .Include(m => m.FreezeRequests)
            .Where(m => m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen)
            .ToListAsync(ct);

        var ptCandidateIds = candidateMemberships
            .Where(m => m.Status == MembershipStatus.Active
                        && m.EndDate.Date >= todayVn
                        && m.Plan != null
                        && (m.Plan.PlanType.Equals("PT", StringComparison.OrdinalIgnoreCase)
                            || m.Plan.PlanType.Equals("PT_PACKAGE", StringComparison.OrdinalIgnoreCase))
                        && m.RemainingSessions <= 0)
            .Select(m => m.Id)
            .ToList();

        var ptIdsWithOpenBookings = ptCandidateIds.Count > 0
            ? await context.Bookings
                .AsNoTracking()
                .Where(b => ptCandidateIds.Contains(b.MembershipId)
                            && (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed))
                .Select(b => b.MembershipId)
                .Distinct()
                .ToHashSetAsync(ct)
            : new HashSet<Guid>();

        var changed = false;
        foreach (var m in candidateMemberships)
        {
            if (m.EndDate.Date < todayVn)
            {
                m.Status = MembershipStatus.Expired;
                changed = true;
                continue;
            }

            var isPt = m.Plan != null && (m.Plan.PlanType.Equals("PT", StringComparison.OrdinalIgnoreCase)
                                          || m.Plan.PlanType.Equals("PT_PACKAGE", StringComparison.OrdinalIgnoreCase));
            if (isPt)
            {
                if (m.Status == MembershipStatus.Active && m.RemainingSessions <= 0 && !ptIdsWithOpenBookings.Contains(m.Id))
                {
                    m.Status = MembershipStatus.Expired;
                    changed = true;
                }
                continue;
            }

            var isFrozenToday = m.FreezeRequests.Any(fr =>
                fr.Status == FreezeRequestStatus.Approved &&
                fr.FromDate.Date <= todayVn &&
                todayVn <= fr.ToDate.Date);

            if (isFrozenToday && m.Status != MembershipStatus.Frozen)
            {
                m.Status = MembershipStatus.Frozen;
                changed = true;
            }
            else if (!isFrozenToday && m.Status == MembershipStatus.Frozen)
            {
                m.Status = MembershipStatus.Active;
                changed = true;
            }
        }

        if (changed)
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
        var todayVn = now.AddHours(7).Date;
        var expiryDays = await settingService.GetIntAsync("EXPIRY_REMINDER_DAYS", 7, null, ct);
        var lowPtThreshold = await settingService.GetIntAsync("LOW_PT_SESSIONS_THRESHOLD", 2, null, ct);
        var expiryCutoffDate = todayVn.AddDays(expiryDays);
        var reminderWindow = TimeSpan.FromHours(24);

        var activeMemberships = await context.Memberships
            .AsNoTracking()
            .Include(m => m.Plan)
            .Include(m => m.Member)
            .Where(m => m.Status == MembershipStatus.Active && m.EndDate.Date >= todayVn)
            .ToListAsync(ct);

        foreach (var m in activeMemberships)
        {
            if (m.EndDate.Date <= expiryCutoffDate)
            {
                var alreadyNotified = await notificationService.ExistsRecentAsync(
                    m.Member.UserId, "EXPIRY_REMINDER", "Membership", m.Id, reminderWindow, ct);

                if (!alreadyNotified)
                {
                    var daysLeft = Math.Max(0, (int)(m.EndDate.Date - todayVn).TotalDays);
                    var msg = daysLeft == 0
                        ? $"Gói {m.Plan.Name} của bạn sẽ hết hạn vào cuối ngày hôm nay ({m.EndDate:dd/MM/yyyy})."
                        : $"Gói {m.Plan.Name} của bạn sẽ hết hạn sau {daysLeft} ngày ({m.EndDate:dd/MM/yyyy}).";
                    await notificationService.SendAsync(
                        m.Member.UserId,
                        "EXPIRY_REMINDER",
                        "Gói tập sắp hết hạn",
                        msg,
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
