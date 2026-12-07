using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.Common.Options;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Implementations;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.UnitTests.Helpers;
using Moq;
using Xunit;

namespace DFGymCenter.UnitTests;

public class ClassBookingWaitlistTests
{
    private readonly Mock<IClassSessionRepository> _sessionRepo = new();
    private readonly Mock<IWaitlistEntryRepository> _waitlistRepo = new();
    private readonly Mock<IBookingRepository> _bookingRepo = new();
    private readonly Mock<IMemberRepository> _memberRepo = new();
    private readonly Mock<IMembershipRepository> _membershipRepo = new();
    private readonly Mock<IReviewRepository> _reviewRepo = new();
    private readonly Mock<INotificationRepository> _notificationRepo = new();
    private readonly Mock<IPTBookingService> _ptBookingService = new();
    private readonly Mock<ISystemSettingService> _settingService = new();
    private readonly Mock<IRealtimeNotifier> _realtimeNotifier = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = UnitOfWorkMockHelper.Create();
    private readonly BusinessRuleOptions _ruleOptions = new()
    {
        WaitlistCutoffHours = 8,
        CancelDeadlineHours = 4
    };

    private ClassBookingService CreateService()
    {
        _unitOfWork.SetupTransactionResult<(RegisterClassResponseDto, Guid, string, string)>();
        _unitOfWork.SetupTransactionResult<(CancelBookingResultDto, List<(Guid, string, string)>)>();

        _settingService
            .Setup(s => s.GetIntAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, int fallback, Guid? _, CancellationToken _) => fallback);

        return new ClassBookingService(
            _sessionRepo.Object,
            _waitlistRepo.Object,
            _bookingRepo.Object,
            _memberRepo.Object,
            _membershipRepo.Object,
            _reviewRepo.Object,
            _notificationRepo.Object,
            _ptBookingService.Object,
            _settingService.Object,
            _realtimeNotifier.Object,
            _ruleOptions,
            _unitOfWork.Object);
    }

    private static (Branch Branch, ClassSession Session) CreateSession(int capacity, DateTime startAtUtc)
    {
        var branch = new Branch
        {
            Name = "Chi nhánh Bến Nghé",
            Status = "ACTIVE",
            IsActive = true
        };
        var trainerUser = new User { FullName = "HLV Trần Minh Khôi" };
        var trainer = new Trainer
        {
            UserId = trainerUser.Id,
            BranchId = branch.Id,
            Branch = branch,
            User = trainerUser
        };
        var gymClass = new GymClass
        {
            BranchId = branch.Id,
            Branch = branch,
            TrainerId = trainer.Id,
            Trainer = trainer,
            Name = "HIIT Burn",
            Room = "Studio A",
            Capacity = capacity
        };
        var session = new ClassSession
        {
            ClassId = gymClass.Id,
            GymClass = gymClass,
            TrainerId = trainer.Id,
            Trainer = trainer,
            SessionDate = startAtUtc.Date,
            StartAt = startAtUtc,
            EndAt = startAtUtc.AddHours(1),
            Status = "SCHEDULED"
        };
        return (branch, session);
    }

    private static (Member Member, Membership Membership) CreateMemberWithPlan(
        string fullName,
        string planName,
        int priorityLevel,
        Guid branchId)
    {
        var user = new User
        {
            FullName = fullName,
            Email = $"{Guid.NewGuid():N}@dfgym.vn",
            Status = UserStatus.Active,
            Role = UserRole.Member
        };
        var member = new Member
        {
            UserId = user.Id,
            User = user
        };
        var plan = new MembershipPlan
        {
            Name = planName,
            PlanType = "MEMBERSHIP",
            PriorityLevel = priorityLevel,
            MaxBookingsPerMonth = 20,
            IsAllBranches = true,
            DurationDays = 30
        };
        var membership = new Membership
        {
            MemberId = member.Id,
            Member = member,
            PlanId = plan.Id,
            Plan = plan,
            BranchId = branchId,
            StartDate = DateTime.UtcNow.AddDays(-5),
            EndDate = DateTime.UtcNow.AddDays(25),
            Status = MembershipStatus.Active
        };
        return (member, membership);
    }

    [Fact]
    public async Task TC13_WaitlistPriorityAndAutoPromotion_PromotesVipOverNormalMember()
    {
        // Arrange: lớp đầy sĩ số (capacity = 1), bắt đầu sau 12 giờ (> 8h cutoff & > 4h cancel deadline)
        var (branch, session) = CreateSession(capacity: 1, DateTime.UtcNow.AddHours(12));
        var (confirmedMember, confirmedMembership) = CreateMemberWithPlan("Học viên Chính thức", "Standard", 1, branch.Id);
        var (normalMember, normalMembership) = CreateMemberWithPlan("Hội viên Thường", "Standard", 1, branch.Id);
        var (vipMember, vipMembership) = CreateMemberWithPlan("Hội viên VIP", "VIP Diamond", 3, branch.Id);

        var confirmedBooking = new Booking
        {
            MemberId = confirmedMember.Id,
            Member = confirmedMember,
            MembershipId = confirmedMembership.Id,
            Membership = confirmedMembership,
            Type = BookingType.Class,
            ClassSessionId = session.Id,
            ClassSession = session,
            Status = BookingStatus.Confirmed
        };

        var confirmedSeats = 1;
        var waitlistStore = new List<WaitlistEntry>();
        var addedBookings = new List<Booking>();
        var sentNotifications = new List<Notification>();

        _sessionRepo.Setup(r => r.GetByIdWithDetailsAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);

        _memberRepo.Setup(r => r.GetByUserIdAsync(normalMember.UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(normalMember);
        _memberRepo.Setup(r => r.GetByUserIdAsync(vipMember.UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(vipMember);

        _membershipRepo.Setup(r => r.GetByMemberIdWithPlanAndFreezeAsync(normalMember.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([normalMembership]);
        _membershipRepo.Setup(r => r.GetByMemberIdWithPlanAndFreezeAsync(vipMember.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([vipMembership]);

        _bookingRepo.Setup(r => r.GetByIdWithDetailsAsync(confirmedBooking.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(confirmedBooking);
        _bookingRepo.Setup(r => r.HasActiveClassBookingAsync(It.IsAny<Guid>(), session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _bookingRepo.Setup(r => r.HasTimeConflictAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _bookingRepo.Setup(r => r.CountMonthlyClassBookingsUsedAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        _bookingRepo.Setup(r => r.CountConfirmedSeatsAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => confirmedSeats);
        _bookingRepo.Setup(r => r.AddAsync(It.IsAny<Booking>(), It.IsAny<CancellationToken>()))
            .Callback<Booking, CancellationToken>((b, _) => addedBookings.Add(b))
            .Returns(Task.CompletedTask);

        _waitlistRepo.Setup(r => r.GetActiveEntryAsync(session.Id, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, Guid mId, CancellationToken _) =>
                waitlistStore.FirstOrDefault(w => w.MemberId == mId && w.Status == "WAITING"));
        _waitlistRepo.Setup(r => r.GetByMemberIdWithDetailsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _waitlistRepo.Setup(r => r.AddAsync(It.IsAny<WaitlistEntry>(), It.IsAny<CancellationToken>()))
            .Callback<WaitlistEntry, CancellationToken>((w, _) =>
            {
                w.Member = w.MemberId == normalMember.Id ? normalMember : vipMember;
                w.ClassSession = session;
                waitlistStore.Add(w);
            })
            .Returns(Task.CompletedTask);
        _waitlistRepo.Setup(r => r.GetWaitingBySessionOrderedAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => waitlistStore
                .Where(w => w.Status == "WAITING")
                .OrderByDescending(w => w.PriorityLevel)
                .ThenBy(w => w.RegisteredAt)
                .ToList());

        _notificationRepo.Setup(r => r.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification, CancellationToken>((n, _) => sentNotifications.Add(n))
            .Returns(Task.CompletedTask);

        var service = CreateService();

        // Act 1: Hội viên gói Thường vào waitlist trước
        var normalWaitRes = await service.RegisterClassSessionAsync(session.Id, normalMember.UserId);
        // Act 2: Hội viên gói VIP vào waitlist sau nhưng PriorityLevel cao hơn
        var vipWaitRes = await service.RegisterClassSessionAsync(session.Id, vipMember.UserId);

        // Assert waitlist priority
        Assert.Equal("WAITLISTED", normalWaitRes.Outcome);
        Assert.Equal(1, normalWaitRes.WaitlistPosition);
        Assert.Equal("WAITLISTED", vipWaitRes.Outcome);
        Assert.Equal(1, vipWaitRes.WaitlistPosition); // VIP vượt lên vị trí #1

        // Act 3: Học viên chính thức hủy chỗ trước giờ học > 4h
        _bookingRepo.Setup(r => r.Update(It.IsAny<Booking>()))
            .Callback<Booking>(b =>
            {
                if (b.Id == confirmedBooking.Id && b.Status == BookingStatus.Cancelled)
                    confirmedSeats = 0;
            });

        var cancelRes = await service.CancelClassBookingAsync(confirmedBooking.Id, confirmedMember.UserId);

        // Assert auto-promotion
        Assert.Equal("Cancelled", cancelRes.Status);
        Assert.True(cancelRes.IsTimely);
        Assert.True(cancelRes.QuotaRefunded);
        Assert.True(cancelRes.PromotedWaitlist);
        Assert.Equal(vipMember.User.FullName, cancelRes.PromotedMemberName);

        var vipEntry = waitlistStore.Single(w => w.MemberId == vipMember.Id);
        var normalEntry = waitlistStore.Single(w => w.MemberId == normalMember.Id);
        Assert.Equal("PROMOTED", vipEntry.Status);
        Assert.Equal("WAITING", normalEntry.Status);

        var promotedBooking = Assert.Single(addedBookings);
        Assert.Equal(vipMember.Id, promotedBooking.MemberId);
        Assert.Equal(BookingStatus.Confirmed, promotedBooking.Status);

        Assert.Contains(sentNotifications, n => n.UserId == confirmedMember.UserId && n.Type == "BOOKING_CANCELLED");
        Assert.Contains(sentNotifications, n => n.UserId == vipMember.UserId && n.Type == "WAITLIST_PROMOTED");
    }

    [Fact]
    public async Task TC14_WaitlistCutoff_RejectsJoinWithin8HoursBeforeStart()
    {
        // Arrange: lớp đầy chỉ còn 3 giờ trước giờ học (< WaitlistCutoffHours = 8h)
        var (branch, session) = CreateSession(capacity: 1, DateTime.UtcNow.AddHours(3));
        var (member, membership) = CreateMemberWithPlan("Hội viên Test", "Gold", 2, branch.Id);

        _sessionRepo.Setup(r => r.GetByIdWithDetailsAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);
        _memberRepo.Setup(r => r.GetByUserIdAsync(member.UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(member);
        _membershipRepo.Setup(r => r.GetByMemberIdWithPlanAndFreezeAsync(member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([membership]);
        _bookingRepo.Setup(r => r.HasActiveClassBookingAsync(member.Id, session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _bookingRepo.Setup(r => r.HasTimeConflictAsync(member.Id, It.IsAny<DateTime>(), It.IsAny<DateTime>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _bookingRepo.Setup(r => r.CountMonthlyClassBookingsUsedAsync(member.Id, It.IsAny<int>(), It.IsAny<int>(), membership.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        _bookingRepo.Setup(r => r.CountConfirmedSeatsAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        _waitlistRepo.Setup(r => r.GetActiveEntryAsync(session.Id, member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((WaitlistEntry?)null);
        _waitlistRepo.Setup(r => r.GetByMemberIdWithDetailsAsync(member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var service = CreateService();

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.RegisterClassSessionAsync(session.Id, member.UserId));
        Assert.Contains("8 giờ", ex.Message);
    }

    [Fact]
    public async Task TC14_LateCancellation_Within4Hours_MarksLateCancelledWithoutQuotaRefund()
    {
        // Arrange: buổi học bắt đầu sau 3 giờ (< CancelDeadlineHours = 4h)
        var (branch, session) = CreateSession(capacity: 10, DateTime.UtcNow.AddHours(3));
        var (member, membership) = CreateMemberWithPlan("Học viên Hủy Muộn", "Gold", 2, branch.Id);
        var booking = new Booking
        {
            MemberId = member.Id,
            Member = member,
            MembershipId = membership.Id,
            Membership = membership,
            Type = BookingType.Class,
            ClassSessionId = session.Id,
            ClassSession = session,
            Status = BookingStatus.Confirmed
        };

        _bookingRepo.Setup(r => r.GetByIdWithDetailsAsync(booking.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(booking);
        _bookingRepo.Setup(r => r.CountConfirmedSeatsAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        _waitlistRepo.Setup(r => r.GetWaitingBySessionOrderedAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var service = CreateService();

        // Act
        var result = await service.CancelClassBookingAsync(booking.Id, member.UserId);

        // Assert
        Assert.Equal("LateCancelled", result.Status);
        Assert.False(result.IsTimely);
        Assert.False(result.QuotaRefunded);
        Assert.Equal(BookingStatus.LateCancelled, booking.Status);
        Assert.Contains("4 giờ", result.Message);
    }
}
