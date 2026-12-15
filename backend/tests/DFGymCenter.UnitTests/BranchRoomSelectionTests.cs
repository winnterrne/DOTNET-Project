using DFGymCenter.Application.Common.Helpers;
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
using INotificationService = DFGymCenter.Application.Common.Interfaces.INotificationService;

namespace DFGymCenter.UnitTests;

public class BranchRoomSelectionTests
{
    private readonly Mock<IGymClassRepository> _classRepo = new();
    private readonly Mock<IClassSessionRepository> _classSessionRepo = new();
    private readonly Mock<IBookingRepository> _bookingRepo = new();
    private readonly Mock<IWaitlistEntryRepository> _waitlistRepo = new();
    private readonly Mock<IBranchRepository> _branchRepo = new();
    private readonly Mock<ITrainerRepository> _trainerRepo = new();
    private readonly Mock<ITrainerAvailabilityRepository> _availabilityRepo = new();
    private readonly Mock<INotificationRepository> _notificationRepo = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = UnitOfWorkMockHelper.Create();

    private GymClassService CreateService() => new(
        _classRepo.Object,
        _classSessionRepo.Object,
        Mock.Of<ISessionRepository>(),
        _waitlistRepo.Object,
        _bookingRepo.Object,
        Mock.Of<ICheckinRepository>(),
        _branchRepo.Object,
        _trainerRepo.Object,
        _availabilityRepo.Object,
        Mock.Of<IMemberRepository>(),
        _notificationRepo.Object,
        Mock.Of<ISystemSettingService>(),
        Mock.Of<IRealtimeNotifier>(),
        new BusinessRuleOptions(),
        Mock.Of<IClassBookingService>(),
        Mock.Of<INotificationService>(),
        Mock.Of<IAppDbContext>(),
        _unitOfWork.Object);

    private static Branch CreateBranch(string name, params string[] rooms) => new()
    {
        Name = name,
        District = "Quận 1",
        Address = "123 Lê Lợi",
        PhoneNumber = "02812345678",
        OperatingHours = "05:30 - 22:00",
        RoomsJson = BranchRoomsHelper.SerializeRooms(rooms),
        Status = "ACTIVE",
        IsActive = true
    };

    private static Trainer CreateTrainer(Guid branchId)
    {
        var user = new User
        {
            FullName = "HLV Minh Khôi",
            Email = "pt@dfgym.vn",
            Status = UserStatus.Active,
            Role = UserRole.Trainer
        };
        return new Trainer
        {
            UserId = user.Id,
            User = user,
            BranchId = branchId
        };
    }

    [Fact]
    public void BranchRoomsHelper_SerializeAndParse_TrimsAndDeduplicatesCaseInsensitively()
    {
        var json = BranchRoomsHelper.SerializeRooms(["  Studio A ", "Studio B", "studio a", "", "   ", "Phòng Yoga"]);
        var rooms = BranchRoomsHelper.ParseRooms(json);

        Assert.Equal(["Studio A", "Studio B", "Phòng Yoga"], rooms);
    }

    [Fact]
    public async Task CreateGymClassAsync_WhenRoomMatchesBranchIgnoringCase_NormalizesRoomAndCreatesClass()
    {
        var branch = CreateBranch("Chi nhánh A", "Studio 1", "Studio 2", "Phòng Yoga");
        var trainer = CreateTrainer(branch.Id);
        GymClass? addedClass = null;

        _branchRepo.Setup(r => r.GetByIdAsync(branch.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(branch);
        _trainerRepo.Setup(r => r.GetWithDetailsAsync(trainer.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(trainer);
        _availabilityRepo.Setup(r => r.GetByTrainerIdAsync(trainer.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _classRepo.Setup(r => r.AddAsync(It.IsAny<GymClass>(), It.IsAny<CancellationToken>()))
            .Callback<GymClass, CancellationToken>((gc, _) =>
            {
                gc.Branch = branch;
                gc.Trainer = trainer;
                addedClass = gc;
            })
            .Returns(Task.CompletedTask);
        _classRepo.Setup(r => r.GetByIdWithDetailsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => addedClass);

        var service = CreateService();
        var result = await service.CreateGymClassAsync(new CreateGymClassRequest
        {
            BranchId = branch.Id,
            TrainerId = trainer.Id,
            Name = "Yoga Sáng",
            Room = "  phòng yoga ",
            Capacity = 15,
            DaysOfWeek = [1],
            StartTime = "07:00",
            DurationMinutes = 60,
            GenerateWeeks = 1
        });

        Assert.NotNull(addedClass);
        Assert.Equal("Phòng Yoga", addedClass!.Room);
        Assert.Equal("Phòng Yoga", result.Room);
    }

    [Fact]
    public async Task CreateGymClassAsync_WhenRoomNotInBranch_ThrowsValidationException()
    {
        var branch = CreateBranch("Chi nhánh 3 phòng", "Phòng A", "Phòng B", "Phòng C");
        _branchRepo.Setup(r => r.GetByIdAsync(branch.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(branch);

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<ValidationException>(() => service.CreateGymClassAsync(new CreateGymClassRequest
        {
            BranchId = branch.Id,
            TrainerId = Guid.NewGuid(),
            Name = "Boxing",
            Room = "Phòng D",
            Capacity = 12,
            DaysOfWeek = [2],
            StartTime = "18:00",
            DurationMinutes = 60
        }));

        Assert.Contains("Phòng D", ex.Message);
        Assert.Contains("Phòng A, Phòng B, Phòng C", ex.Message);
    }

    [Fact]
    public async Task CreateGymClassAsync_WhenBranchHasNoRooms_ThrowsValidationException()
    {
        var branch = CreateBranch("Chi nhánh Trống");
        _branchRepo.Setup(r => r.GetByIdAsync(branch.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(branch);

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<ValidationException>(() => service.CreateGymClassAsync(new CreateGymClassRequest
        {
            BranchId = branch.Id,
            TrainerId = Guid.NewGuid(),
            Name = "HIIT",
            Room = "Studio A",
            Capacity = 10,
            DaysOfWeek = [3],
            StartTime = "09:00",
            DurationMinutes = 45
        }));

        Assert.Contains("chưa cấu hình danh sách phòng tập", ex.Message);
    }

    [Fact]
    public async Task UpdateGymClassAsync_WhenRoomNotInTargetBranch_ThrowsValidationException()
    {
        var branch1 = CreateBranch("Chi nhánh 1", "Studio 1A", "Studio 1B");
        var branch2 = CreateBranch("Chi nhánh 2", "Studio 2A", "Studio 2B", "Studio 2C");
        var trainer = CreateTrainer(branch2.Id);
        var existingClass = new GymClass
        {
            BranchId = branch1.Id,
            Branch = branch1,
            TrainerId = trainer.Id,
            Trainer = trainer,
            Name = "Pilates",
            Room = "Studio 1A",
            Capacity = 12,
            DayOfWeek = 1,
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(9, 0, 0)
        };

        _classRepo.Setup(r => r.GetByIdWithDetailsAsync(existingClass.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingClass);
        _branchRepo.Setup(r => r.GetByIdAsync(branch2.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(branch2);

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<ValidationException>(() => service.UpdateGymClassAsync(existingClass.Id, new UpdateGymClassRequest
        {
            BranchId = branch2.Id,
            TrainerId = trainer.Id,
            Name = "Pilates",
            Room = "Studio 1A",
            Capacity = 12,
            DaysOfWeek = [1],
            StartTime = "08:00",
            DurationMinutes = 60
        }));

        Assert.Contains("Chi nhánh 2", ex.Message);
        Assert.Contains("Studio 2A, Studio 2B, Studio 2C", ex.Message);
    }

    [Fact]
    public async Task RescheduleSessionAsync_WhenRoomNotInBranch_ThrowsValidationException()
    {
        var branch = CreateBranch("Chi nhánh Landmark", "Studio Panorama", "Phòng Pilates", "Phòng PT VIP");
        var trainer = CreateTrainer(branch.Id);
        var gymClass = new GymClass
        {
            BranchId = branch.Id,
            Branch = branch,
            TrainerId = trainer.Id,
            Trainer = trainer,
            Name = "Pilates Core",
            Room = "Phòng Pilates",
            Capacity = 12
        };
        var futureStart = DateTime.UtcNow.AddDays(2);
        var session = new ClassSession
        {
            ClassId = gymClass.Id,
            GymClass = gymClass,
            TrainerId = trainer.Id,
            Trainer = trainer,
            SessionDate = futureStart.Date,
            StartAt = futureStart,
            EndAt = futureStart.AddHours(1),
            Status = "SCHEDULED"
        };

        _classSessionRepo.Setup(r => r.GetByIdWithDetailsAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);

        var service = CreateService();
        var futureDate = DateTime.UtcNow.AddHours(7).Date.AddDays(3);

        var ex = await Assert.ThrowsAsync<ValidationException>(() => service.RescheduleSessionAsync(session.Id, new RescheduleSessionRequest
        {
            SessionDate = futureDate,
            StartTime = "10:00",
            DurationMinutes = 60,
            Room = "Phòng Không Tồn Tại"
        }));

        Assert.Contains("không thuộc chi nhánh", ex.Message);
    }

    [Fact]
    public async Task RescheduleSessionAsync_WhenRoomInBranch_UpdatesClassRoom()
    {
        var branch = CreateBranch("Chi nhánh Landmark", "Studio Panorama", "Phòng Pilates", "Phòng PT VIP");
        var trainer = CreateTrainer(branch.Id);
        var gymClass = new GymClass
        {
            BranchId = branch.Id,
            Branch = branch,
            TrainerId = trainer.Id,
            Trainer = trainer,
            Name = "Pilates Core",
            Room = "Phòng Pilates",
            Capacity = 12
        };
        var futureStart = DateTime.UtcNow.AddDays(2);
        var session = new ClassSession
        {
            ClassId = gymClass.Id,
            GymClass = gymClass,
            TrainerId = trainer.Id,
            Trainer = trainer,
            SessionDate = futureStart.Date,
            StartAt = futureStart,
            EndAt = futureStart.AddHours(1),
            Status = "SCHEDULED"
        };

        _classSessionRepo.Setup(r => r.GetByIdWithDetailsAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);
        _classSessionRepo.Setup(r => r.GetSessionsWithDetailsAsync(
                It.IsAny<Guid?>(),
                It.IsAny<Guid?>(),
                It.IsAny<Guid?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _availabilityRepo.Setup(r => r.GetByTrainerIdAsync(trainer.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var service = CreateService();
        var futureDate = DateTime.UtcNow.AddHours(7).Date.AddDays(3);

        var result = await service.RescheduleSessionAsync(session.Id, new RescheduleSessionRequest
        {
            SessionDate = futureDate,
            StartTime = "10:00",
            DurationMinutes = 60,
            Room = "studio panorama"
        });

        Assert.Equal("Studio Panorama", gymClass.Room);
        Assert.Equal("Studio Panorama", result.Room);
    }

    [Fact]
    public async Task CreateGymClassAsync_WhenTrainerBelongsToDifferentBranch_ThrowsValidationException()
    {
        var branch1 = CreateBranch("Chi nhánh Bến Nghé", "Studio A", "Studio B");
        var branch2 = CreateBranch("Chi nhánh Landmark", "Studio Panorama", "Phòng Pilates");
        var landmarkTrainer = CreateTrainer(branch2.Id);

        _branchRepo.Setup(r => r.GetByIdAsync(branch1.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(branch1);
        _trainerRepo.Setup(r => r.GetWithDetailsAsync(landmarkTrainer.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(landmarkTrainer);

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<ValidationException>(() => service.CreateGymClassAsync(new CreateGymClassRequest
        {
            BranchId = branch1.Id,
            TrainerId = landmarkTrainer.Id,
            Name = "Yoga Flow",
            Room = "Studio A",
            Capacity = 15,
            DaysOfWeek = [1],
            StartTime = "08:00",
            DurationMinutes = 60
        }));

        Assert.Contains("không thuộc chi nhánh", ex.Message);
        Assert.Contains("Chi nhánh Bến Nghé", ex.Message);
    }

    [Fact]
    public async Task UpdateGymClassAsync_WhenTrainerBelongsToDifferentBranch_ThrowsValidationException()
    {
        var branch1 = CreateBranch("Chi nhánh Bến Nghé", "Studio A", "Studio B");
        var branch2 = CreateBranch("Chi nhánh Landmark", "Studio Panorama", "Phòng Pilates");
        var trainerBranch1 = CreateTrainer(branch1.Id);
        var existingClass = new GymClass
        {
            BranchId = branch1.Id,
            Branch = branch1,
            TrainerId = trainerBranch1.Id,
            Trainer = trainerBranch1,
            Name = "Yoga Flow",
            Room = "Studio A",
            Capacity = 15,
            DayOfWeek = 1,
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(9, 0, 0)
        };

        _classRepo.Setup(r => r.GetByIdWithDetailsAsync(existingClass.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingClass);
        _branchRepo.Setup(r => r.GetByIdAsync(branch2.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(branch2);
        _trainerRepo.Setup(r => r.GetWithDetailsAsync(trainerBranch1.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(trainerBranch1);

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<ValidationException>(() => service.UpdateGymClassAsync(existingClass.Id, new UpdateGymClassRequest
        {
            BranchId = branch2.Id,
            TrainerId = trainerBranch1.Id,
            Name = "Yoga Flow",
            Room = "Studio Panorama",
            Capacity = 15,
            DaysOfWeek = [1],
            StartTime = "08:00",
            DurationMinutes = 60
        }));

        Assert.Contains("không thuộc chi nhánh", ex.Message);
        Assert.Contains("Chi nhánh Landmark", ex.Message);
    }

    [Fact]
    public async Task RescheduleSessionAsync_WhenTrainerBelongsToDifferentBranch_ThrowsValidationException()
    {
        var branch1 = CreateBranch("Chi nhánh Landmark", "Studio Panorama", "Phòng Pilates");
        var branch2 = CreateBranch("Chi nhánh Sân Bay", "Studio A", "Studio HIIT");
        var trainer1 = CreateTrainer(branch1.Id);
        var trainer2 = CreateTrainer(branch2.Id);
        var gymClass = new GymClass
        {
            BranchId = branch1.Id,
            Branch = branch1,
            TrainerId = trainer1.Id,
            Trainer = trainer1,
            Name = "Pilates Core",
            Room = "Phòng Pilates",
            Capacity = 12
        };
        var futureStart = DateTime.UtcNow.AddDays(2);
        var session = new ClassSession
        {
            ClassId = gymClass.Id,
            GymClass = gymClass,
            TrainerId = trainer1.Id,
            Trainer = trainer1,
            SessionDate = futureStart.Date,
            StartAt = futureStart,
            EndAt = futureStart.AddHours(1),
            Status = "SCHEDULED"
        };

        _classSessionRepo.Setup(r => r.GetByIdWithDetailsAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);
        _trainerRepo.Setup(r => r.GetWithDetailsAsync(trainer2.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(trainer2);

        var service = CreateService();
        var futureDate = DateTime.UtcNow.AddHours(7).Date.AddDays(3);

        var ex = await Assert.ThrowsAsync<ValidationException>(() => service.RescheduleSessionAsync(session.Id, new RescheduleSessionRequest
        {
            SessionDate = futureDate,
            StartTime = "10:00",
            DurationMinutes = 60,
            Room = "Studio Panorama",
            TrainerId = trainer2.Id
        }));

        Assert.Contains("không thuộc chi nhánh", ex.Message);
        Assert.Contains("Chi nhánh Landmark", ex.Message);
    }
}
