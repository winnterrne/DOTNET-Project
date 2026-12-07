using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.Common.Options;
using DFGymCenter.Application.Services.Implementations;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.UnitTests.Helpers;
using Moq;
using Xunit;

namespace DFGymCenter.UnitTests;

public class BackgroundJobsUnitTests
{
    [Fact]
    public async Task TC28_AutoCheckoutExpiredSessions_ClosesOnlyPastCloseTimeCheckins()
    {
        // Arrange
        var checkinRepo = new Mock<ICheckinRepository>();
        var settingService = new Mock<ISystemSettingService>();
        var unitOfWork = UnitOfWorkMockHelper.Create();

        var expiredBranch = new Branch
        {
            Name = "Chi nhánh Bến Nghé",
            CloseTime = new TimeSpan(22, 0, 0),
            Status = "ACTIVE",
            IsActive = true
        };

        // Chọn ngày check-in từ hôm qua (giờ VN) để nhánh isFromPreviousDay luôn đúng ở mọi khung giờ chạy test
        var yesterdayCheckin = new Checkin
        {
            MemberId = Guid.NewGuid(),
            BranchId = expiredBranch.Id,
            Branch = expiredBranch,
            Method = CheckinMethod.QR,
            CheckInAt = DateTime.UtcNow.AddDays(-1).AddHours(-2),
            CheckOutAt = null,
            IsAutoCheckout = false
        };

        var nowLocal = DateTime.UtcNow.AddHours(7);
        var openCheckins = new List<Checkin> { yesterdayCheckin };

        Checkin? activeTodayCheckin = null;
        if (nowLocal.TimeOfDay < new TimeSpan(23, 55, 0))
        {
            var activeBranch = new Branch
            {
                Name = "Chi nhánh Thảo Điền (24h test)",
                CloseTime = new TimeSpan(23, 59, 59),
                Status = "ACTIVE",
                IsActive = true
            };
            activeTodayCheckin = new Checkin
            {
                MemberId = Guid.NewGuid(),
                BranchId = activeBranch.Id,
                Branch = activeBranch,
                Method = CheckinMethod.QR,
                CheckInAt = DateTime.UtcNow.AddMinutes(-10),
                CheckOutAt = null,
                IsAutoCheckout = false
            };
            openCheckins.Add(activeTodayCheckin);

            settingService
                .Setup(s => s.GetValueAsync("AUTO_CHECKOUT_TIME", It.IsAny<string>(), activeBranch.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync("23:59:59");
        }

        settingService
            .Setup(s => s.GetValueAsync("AUTO_CHECKOUT_TIME", It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync("22:00");
        settingService
            .Setup(s => s.GetValueAsync("AUTO_CHECKOUT_TIME", It.IsAny<string>(), expiredBranch.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync("22:00");

        checkinRepo.Setup(r => r.GetAllOpenCheckinsWithBranchAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(openCheckins);

        var service = new CheckinService(
            Mock.Of<IAppDbContext>(),
            checkinRepo.Object,
            Mock.Of<IMemberCardRepository>(),
            Mock.Of<IMemberRepository>(),
            Mock.Of<IMembershipRepository>(),
            Mock.Of<IBookingRepository>(),
            Mock.Of<IBranchRepository>(),
            Mock.Of<IStaffRepository>(),
            Mock.Of<IFreezeRequestRepository>(),
            Mock.Of<IEquipmentIssueRepository>(),
            settingService.Object,
            unitOfWork.Object);

        // Act
        var closedCount = await service.AutoCheckoutExpiredSessionsAsync();

        // Assert
        Assert.Equal(1, closedCount);
        Assert.NotNull(yesterdayCheckin.CheckOutAt);
        Assert.True(yesterdayCheckin.IsAutoCheckout);
        if (activeTodayCheckin != null)
        {
            Assert.Null(activeTodayCheckin.CheckOutAt);
            Assert.False(activeTodayCheckin.IsAutoCheckout);
        }
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TC29_ProcessPendingPtTimeouts_AutoCancelsRefundsSessionAndReopensSlot()
    {
        // Arrange
        var bookingRepo = new Mock<IBookingRepository>();
        var notificationRepo = new Mock<INotificationRepository>();
        var settingService = new Mock<ISystemSettingService>();
        var unitOfWork = UnitOfWorkMockHelper.Create();
        unitOfWork.SetupTransactionResult<int>();

        settingService
            .Setup(s => s.GetIntAsync("PT_CONFIRM_TIMEOUT_HOURS", It.IsAny<int>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(4);

        var memberUser = new User
        {
            FullName = "Nguyễn Hoàng Nam"
        };
        var member = new Member
        {
            UserId = memberUser.Id,
            User = memberUser
        };
        var trainerUser = new User
        {
            FullName = "HLV Trần Minh Khôi"
        };
        var trainer = new Trainer
        {
            UserId = trainerUser.Id,
            User = trainerUser
        };
        var slot = new TrainerAvailability
        {
            TrainerId = trainer.Id,
            Trainer = trainer,
            StartAt = DateTime.UtcNow.AddHours(2),
            EndAt = DateTime.UtcNow.AddHours(3),
            IsBooked = true
        };
        var membership = new Membership
        {
            MemberId = member.Id,
            RemainingSessions = 4,
            Status = MembershipStatus.Active
        };
        var overdueBooking = new Booking
        {
            MemberId = member.Id,
            Member = member,
            MembershipId = membership.Id,
            Membership = membership,
            AvailabilityId = slot.Id,
            Availability = slot,
            Type = BookingType.PersonalTrainer,
            Status = BookingStatus.Pending
        };

        var notifications = new List<Notification>();
        bookingRepo
            .Setup(r => r.GetPendingPtBookingsPastTimeoutAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([overdueBooking]);
        notificationRepo
            .Setup(r => r.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification, CancellationToken>((n, _) => notifications.Add(n))
            .Returns(Task.CompletedTask);

        var service = new PersonalTrainerService(
            Mock.Of<IMemberRepository>(),
            Mock.Of<ITrainerRepository>(),
            Mock.Of<ITrainerAvailabilityRepository>(),
            Mock.Of<IMembershipRepository>(),
            bookingRepo.Object,
            Mock.Of<ICheckinRepository>(),
            notificationRepo.Object,
            settingService.Object,
            new BusinessRuleOptions { PtConfirmTimeoutHours = 4 },
            unitOfWork.Object);

        // Act
        var cancelledCount = await service.ProcessPendingPtTimeoutsAsync();

        // Assert
        Assert.Equal(1, cancelledCount);
        Assert.Equal(BookingStatus.AutoCancelled, overdueBooking.Status);
        Assert.NotNull(overdueBooking.CancelledAt);
        Assert.False(slot.IsBooked);
        Assert.Equal(5, membership.RemainingSessions);
        Assert.Equal(2, notifications.Count);
        Assert.Contains(notifications, n => n.UserId == memberUser.Id && n.Type == "PT_AUTO_CANCELLED");
        Assert.Contains(notifications, n => n.UserId == trainerUser.Id && n.Type == "PT_AUTO_CANCELLED");
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
