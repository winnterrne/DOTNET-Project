using DFGymCenter.Application.DTOs.Report;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Interfaces;

namespace DFGymCenter.Application.Services.Implementations;

public class ReportService : IReportService
{
    private static readonly string[] Palette =
    {
        "#7c5cff", "#ff5c8a", "#00d1b2", "#ffb020", "#3fa9ff", "#a259ff", "#2ed47a"
    };

    private readonly IBranchRepository _branchRepository;
    private readonly IPaymentRepository _paymentRepository;
    private readonly IMembershipRepository _membershipRepository;
    private readonly IMemberRepository _memberRepository;
    private readonly ICheckinRepository _checkinRepository;
    private readonly IGymClassRepository _gymClassRepository;
    private readonly IClassSessionRepository _classSessionRepository;
    private readonly IReviewRepository _reviewRepository;
    private readonly ITrainerRepository _trainerRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly IEquipmentRepository _equipmentRepository;
    private readonly IEquipmentIssueRepository _equipmentIssueRepository;

    public ReportService(
        IBranchRepository branchRepository,
        IPaymentRepository paymentRepository,
        IMembershipRepository membershipRepository,
        IMemberRepository memberRepository,
        ICheckinRepository checkinRepository,
        IGymClassRepository gymClassRepository,
        IClassSessionRepository classSessionRepository,
        IReviewRepository reviewRepository,
        ITrainerRepository trainerRepository,
        IBookingRepository bookingRepository,
        IEquipmentRepository equipmentRepository,
        IEquipmentIssueRepository equipmentIssueRepository)
    {
        _branchRepository = branchRepository;
        _paymentRepository = paymentRepository;
        _membershipRepository = membershipRepository;
        _memberRepository = memberRepository;
        _checkinRepository = checkinRepository;
        _gymClassRepository = gymClassRepository;
        _classSessionRepository = classSessionRepository;
        _reviewRepository = reviewRepository;
        _trainerRepository = trainerRepository;
        _bookingRepository = bookingRepository;
        _equipmentRepository = equipmentRepository;
        _equipmentIssueRepository = equipmentIssueRepository;
    }

    private static bool IsPtPayment(Payment p) =>
        SchedulingHelpers.IsPtPlan(p.Membership?.Plan?.PlanType) ||
        (p.Membership?.Plan?.Name?.Contains("PT", StringComparison.OrdinalIgnoreCase) ?? false);

    private static (decimal Membership, decimal Pt) SplitRevenue(IEnumerable<Payment> items)
    {
        var ptRev = 0m;
        var msRev = 0m;
        foreach (var p in items)
        {
            if (IsPtPayment(p))
            {
                ptRev += p.Amount;
            }
            else
            {
                msRev += p.Amount;
            }
        }
        return (msRev, ptRev);
    }

    public async Task<ReportOverviewDto> GetOverviewAsync(
        Guid? branchId = null,
        int months = 6,
        CancellationToken cancellationToken = default)
    {
        months = Math.Clamp(months, 1, 24);
        var now = DateTime.UtcNow;
        var todayVn = SchedulingHelpers.ToVietnamDate(now);

        var monthStarts = Enumerable.Range(0, months)
            .Select(i => new DateTime(todayVn.Year, todayVn.Month, 1).AddMonths(-(months - 1 - i)))
            .ToList();

        var branches = await _branchRepository.GetAllAsync(cancellationToken);
        var payments = await _paymentRepository.GetCompletedWithDetailsAsync(branchId, cancellationToken);
        var memberships = await _membershipRepository.GetAllWithPlanAsync(branchId, cancellationToken);

        var memberIds = branchId.HasValue
            ? memberships.Select(m => m.MemberId).Distinct().ToHashSet()
            : (await _memberRepository.GetAllIdsAsync(cancellationToken)).ToHashSet();

        static DateTime ToVnDateOrDate(DateTime dt) =>
            dt.TimeOfDay == TimeSpan.Zero ? dt.Date : SchedulingHelpers.ToVietnamDate(dt);

        bool ActiveOn(Guid memberId, DateTime date) =>
            memberships.Any(m =>
                m.MemberId == memberId &&
                (m.Status == MembershipStatus.Active ||
                 m.Status == MembershipStatus.Frozen ||
                 (date < todayVn && m.Status == MembershipStatus.Expired)) &&
                ToVnDateOrDate(m.StartDate) <= date &&
                date <= ToVnDateOrDate(m.EndDate));

        var activeMembersNow = memberIds.Count(id => ActiveOn(id, todayVn));

        var validGymMemberships = memberships
            .Where(m =>
                m.Status != MembershipStatus.Pending &&
                m.Status != MembershipStatus.Cancelled &&
                m.Plan != null &&
                !SchedulingHelpers.IsPtPlan(m.Plan.PlanType))
            .ToList();

        var gymMemberGroups = validGymMemberships.GroupBy(m => m.MemberId).ToList();
        var renewedMembersCount = gymMemberGroups.Count(g => g.Count() > 1 || g.Any(m => m.RenewedFromId.HasValue));
        var eligibleRenewalCount = gymMemberGroups.Count(g =>
            g.Count() > 1 ||
            g.Any(m => m.RenewedFromId.HasValue || ToVnDateOrDate(m.EndDate) < todayVn || m.Status == MembershipStatus.Expired));
        var renewalRate = eligibleRenewalCount > 0
            ? Math.Round((double)renewedMembersCount / eligibleRenewalCount * 100, 1)
            : 0;

        var revenue = monthStarts.Select(ms =>
        {
            var me = ms.AddMonths(1);
            var key = ms.ToString("yyyy-MM");
            var label = $"T{ms.Month}/{ms.Year % 100:D2}";
            var inMonth = payments.Where(p =>
            {
                var dtVn = SchedulingHelpers.ToVietnamDate(p.PaidAt ?? p.CreatedAt);
                return dtVn >= ms && dtVn < me;
            }).ToList();

            var (msRev, ptRev) = SplitRevenue(inMonth);

            var byBranch = branches.ToDictionary(
                b => b.Id.ToString(),
                b => inMonth.Where(p => p.Membership.BranchId == b.Id).Sum(p => p.Amount)
            );

            return new MonthlyRevenueDto(key, label, msRev, ptRev, byBranch);
        }).ToList();

        var dailyRevenue = Enumerable.Range(0, 14)
            .Select(i => todayVn.AddDays(-(13 - i)))
            .Select(day =>
            {
                var inDay = payments.Where(p => SchedulingHelpers.ToVietnamDate(p.PaidAt ?? p.CreatedAt) == day);
                var (msRev, ptRev) = SplitRevenue(inDay);
                return new DailyRevenueDto(
                    day.ToString("yyyy-MM-dd"),
                    day.ToString("dd/MM"),
                    msRev,
                    ptRev,
                    msRev + ptRev
                );
            })
            .ToList();

        var paymentYears = payments
            .Select(p => SchedulingHelpers.ToVietnamDate(p.PaidAt ?? p.CreatedAt).Year)
            .Distinct()
            .ToHashSet();
        paymentYears.Add(todayVn.Year);

        var yearlyRevenue = paymentYears
            .OrderBy(y => y)
            .Select(year =>
            {
                var inYear = payments.Where(p => SchedulingHelpers.ToVietnamDate(p.PaidAt ?? p.CreatedAt).Year == year);
                var (msRev, ptRev) = SplitRevenue(inYear);
                return new YearlyRevenueDto(year, year.ToString(), msRev, ptRev, msRev + ptRev);
            })
            .ToList();

        var planRevenue = payments
            .GroupBy(p => new
            {
                Name = p.Membership?.Plan?.Name ?? "Gói khác",
                PlanType = IsPtPayment(p) ? "PT" : "MEMBERSHIP"
            })
            .Select(g => new
            {
                g.Key.Name,
                g.Key.PlanType,
                Transactions = g.Count(),
                Revenue = g.Sum(p => p.Amount)
            })
            .OrderByDescending(x => x.Revenue)
            .Select((x, idx) => new PlanRevenueDto(
                x.Name,
                x.PlanType,
                x.Transactions,
                x.Revenue,
                Palette[idx % Palette.Length]
            ))
            .ToList();

        var churn = monthStarts.Select(ms =>
        {
            var me = ms.AddMonths(1).AddDays(-1);
            var end = me > todayVn ? todayVn : me;
            var key = ms.ToString("yyyy-MM");
            var label = $"T{ms.Month}/{ms.Year % 100:D2}";

            var activeStart = memberIds.Where(id => ActiveOn(id, ms)).ToList();
            var lost = activeStart.Count(id =>
                !ActiveOn(id, end) &&
                !memberships.Any(m =>
                    m.MemberId == id &&
                    m.Status != MembershipStatus.Pending &&
                    m.Status != MembershipStatus.Cancelled &&
                    ToVnDateOrDate(m.StartDate) > ms &&
                    ToVnDateOrDate(m.StartDate) <= end));

            var newMembers = memberIds.Count(id =>
            {
                var first = memberships
                    .Where(m => m.MemberId == id && m.Status != MembershipStatus.Pending && m.Status != MembershipStatus.Cancelled)
                    .OrderBy(m => m.StartDate)
                    .FirstOrDefault();
                if (first == null) return false;
                var firstVn = ToVnDateOrDate(first.StartDate);
                return firstVn >= ms && firstVn <= me;
            });

            var rate = activeStart.Count > 0 ? Math.Round((double)lost / activeStart.Count * 100, 1) : 0;
            return new MonthlyChurnDto(key, label, activeStart.Count, lost, newMembers, rate);
        }).ToList();

        var activeMs = memberships
            .Where(m =>
                (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) &&
                ToVnDateOrDate(m.StartDate) <= todayVn &&
                todayVn <= ToVnDateOrDate(m.EndDate))
            .ToList();
        var planUsage = activeMs
            .GroupBy(m => m.Plan.Name)
            .Select((g, idx) => new PlanUsageDto(g.Key, g.Count(), Palette[idx % Palette.Length]))
            .ToList();

        var allCheckins = await _checkinRepository.GetAllByBranchAsync(branchId: null, cancellationToken);
        var allOpenCheckins = allCheckins.Where(c => c.CheckOutAt == null).ToList();

        var branchPresences = branches.Select(b => new BranchPresenceDto(
            b.Id,
            b.Name,
            b.OperatingHours,
            allOpenCheckins.Count(c => c.BranchId == b.Id)
        )).ToList();

        var filteredCheckins = branchId.HasValue
            ? allCheckins.Where(c => c.BranchId == branchId.Value).ToList()
            : allCheckins.ToList();

        var todayCheckinCount = filteredCheckins.Count(c => SchedulingHelpers.ToVietnamDate(c.CheckInAt) == todayVn);

        var visits = monthStarts.Select(ms =>
        {
            var me = ms.AddMonths(1);
            var label = $"T{ms.Month}/{ms.Year % 100:D2}";
            return new MonthlyVisitDto(label, filteredCheckins.Count(c =>
            {
                var dtVn = SchedulingHelpers.ToVietnamDate(c.CheckInAt);
                return dtVn >= ms && dtVn < me;
            }));
        }).ToList();

        var hours = Enumerable.Range(5, 18).Select(h => new HourlyCheckinDto(
            $"{h}h",
            filteredCheckins.Count(c => SchedulingHelpers.Utc(c.CheckInAt).Add(SchedulingHelpers.VietnamOffset).Hour == h)
        )).ToList();

        var gymClasses = await _gymClassRepository.GetAllWithBranchAsync(branchId, cancellationToken);
        var sessions = await _classSessionRepository.GetPastNonCancelledWithDetailsAsync(now, cancellationToken);
        var branchClassIds = gymClasses.Select(c => c.Id).ToHashSet();
        var scopedSessions = branchId.HasValue
            ? sessions.Where(s => branchClassIds.Contains(s.ClassId)).ToList()
            : sessions.ToList();
        var reviews = await _reviewRepository.GetAllAsync(cancellationToken);

        var classReports = gymClasses.Select(c =>
        {
            var ss = scopedSessions.Where(s => s.ClassId == c.Id).ToList();
            var bks = ss.SelectMany(s => s.Bookings).ToList();
            var booked = bks.Count(b => b.Status != BookingStatus.Cancelled
                                     && b.Status != BookingStatus.Rejected
                                     && b.Status != BookingStatus.AutoCancelled);
            var attended = bks.Count(b => b.Status == BookingStatus.Attended ||
                                          b.Status.ToString().Equals("Completed", StringComparison.OrdinalIgnoreCase));
            var cap = c.Capacity > 0 ? c.Capacity : 20;
            var fill = ss.Count > 0 ? (int)Math.Round((double)booked / (ss.Count * cap) * 100) : 0;
            var attRate = booked > 0 ? (int)Math.Round((double)attended / booked * 100) : 0;
            var waitlisted = ss.Sum(s => s.WaitlistEntries.Count);
            var rv = reviews.Where(r => r.ClassId == c.Id).ToList();
            var trainerName = ss.FirstOrDefault()?.Trainer?.User?.FullName ?? "—";

            return new ClassReportDto(
                c.Id,
                c.Name,
                c.Branch?.Name ?? "—",
                trainerName,
                ss.Count,
                Math.Min(fill, 100),
                Math.Min(attRate, 100),
                waitlisted,
                rv.Count > 0 ? Math.Round(rv.Average(r => r.Rating), 1) : 0,
                rv.Count
            );
        }).ToList();

        var trainers = await _trainerRepository.GetAllWithDetailsAsync(branchId, cancellationToken);
        var ptBookings = await _bookingRepository.GetAllPtBookingsWithAvailabilityAsync(cancellationToken);

        var trainerReports = trainers.Select(t =>
        {
            var pt = ptBookings.Where(b => b.Availability != null && b.Availability.TrainerId == t.Id).ToList();
            var done = pt.Count(b => b.Status == BookingStatus.Attended ||
                                     b.Status.ToString().Equals("Completed", StringComparison.OrdinalIgnoreCase));
            var noShow = pt.Count(b => b.Status == BookingStatus.NoShow);
            var rejected = pt.Count(b => b.Status == BookingStatus.Rejected || b.Status == BookingStatus.Cancelled);
            var clsCount = scopedSessions.Count(s => s.TrainerId == t.Id);
            var rv = reviews.Where(r => r.TrainerId == t.Id).ToList();

            return new TrainerReportDto(
                t.Id,
                t.User?.FullName ?? "HLV",
                done,
                noShow,
                rejected,
                clsCount,
                rv.Count > 0 ? Math.Round(rv.Average(r => r.Rating), 2) : 0,
                rv.Count
            );
        }).ToList();

        var recentPayments = payments.Take(6).Select(p => new RecentPaymentDto(
            p.Id,
            p.Membership.Member?.User?.FullName ?? "Hội viên",
            p.Membership.Plan?.Name ?? "Thanh toán gói tập",
            p.Amount,
            SchedulingHelpers.Utc(p.PaidAt ?? p.CreatedAt)
        )).ToList();

        var equipments = await _equipmentRepository.GetAllByBranchAsync(branchId, cancellationToken);
        var equipmentIssues = await _equipmentIssueRepository.GetReportsWithDetailsAsync(
            equipmentId: null,
            branchId: branchId,
            cancellationToken: cancellationToken);

        var totalEq = equipments.Count;
        var operationalEq = equipments.Count(e => e.Status == EquipmentStatus.Operational);
        var maintenanceEq = equipments.Count(e => e.Status == EquipmentStatus.UnderMaintenance);
        var brokenEq = equipments.Count(e => e.Status == EquipmentStatus.Broken);
        var decommissionedEq = equipments.Count(e => e.Status == EquipmentStatus.Decommissioned);
        var openIssuesCount = equipmentIssues.Count(i =>
            i.Status == IssueStatus.Open || i.Status == IssueStatus.Investigating);
        var usableEq = totalEq - decommissionedEq;
        var readyRate = usableEq > 0
            ? Math.Round((double)operationalEq / usableEq * 100, 1)
            : 0;

        var equipmentStatus = new EquipmentStatusSummaryDto(
            totalEq,
            operationalEq,
            maintenanceEq,
            brokenEq,
            decommissionedEq,
            openIssuesCount,
            readyRate
        );

        return new ReportOverviewDto(
            activeMembersNow,
            memberIds.Count,
            todayCheckinCount,
            renewalRate,
            branchPresences,
            revenue,
            dailyRevenue,
            yearlyRevenue,
            planRevenue,
            churn,
            planUsage,
            visits,
            hours,
            classReports,
            trainerReports,
            recentPayments,
            equipmentStatus
        );
    }
}
