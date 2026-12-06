using System.Data;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;

namespace DFGymCenter.Application.Services.Implementations;

public class TrainerService : ITrainerService
{
    private readonly ITrainerRepository _trainerRepository;
    private readonly ITrainerAvailabilityRepository _availabilityRepository;
    private readonly IClassSessionRepository _classSessionRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly IBranchRepository _branchRepository;
    private readonly IUnitOfWork _unitOfWork;

    public TrainerService(
        ITrainerRepository trainerRepository,
        ITrainerAvailabilityRepository availabilityRepository,
        IClassSessionRepository classSessionRepository,
        IBookingRepository bookingRepository,
        IBranchRepository branchRepository,
        IUnitOfWork unitOfWork)
    {
        _trainerRepository = trainerRepository;
        _availabilityRepository = availabilityRepository;
        _classSessionRepository = classSessionRepository;
        _bookingRepository = bookingRepository;
        _branchRepository = branchRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<IEnumerable<TrainerDto>> GetAllTrainersAsync(Guid? branchId = null, bool includeContact = false, CancellationToken cancellationToken = default)
    {
        var trainers = await _trainerRepository.GetAllWithDetailsAsync(branchId, cancellationToken);
        return trainers.Select(t => MapToDto(t, includeContact));
    }

    public async Task<TrainerDto?> GetTrainerByIdAsync(Guid id, bool includeContact = false, CancellationToken cancellationToken = default)
    {
        var trainer = await _trainerRepository.GetWithDetailsAsync(id, cancellationToken);
        return trainer == null ? null : MapToDto(trainer, includeContact);
    }

    public async Task<TrainerDto?> GetCurrentTrainerProfileAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var trainer = await _trainerRepository.GetByUserIdWithDetailsAsync(
            userId,
            includeAvailabilities: true,
            asNoTracking: true,
            cancellationToken);

        return trainer == null ? null : MapToDto(trainer, includeContact: true);
    }

    public async Task<TrainerDto> UpdateTrainerProfileAsync(Guid userId, UpdateTrainerProfileRequest request, CancellationToken cancellationToken = default)
    {
        var trainer = await _trainerRepository.GetByUserIdWithDetailsAsync(
            userId,
            includeAvailabilities: false,
            asNoTracking: false,
            cancellationToken);

        if (trainer == null)
            throw new NotFoundException("Trainer profile not found for current user.");

        if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty && request.BranchId.Value != trainer.BranchId)
            throw new ValidationException("Vui lòng liên hệ Quản trị viên để chuyển chi nhánh công tác.");

        if (request.Specialty != null) trainer.Specialty = request.Specialty;
        if (request.ExperienceYears >= 0) trainer.ExperienceYears = request.ExperienceYears;
        if (request.Bio != null) trainer.Bio = request.Bio;
        if (request.Certifications != null)
            trainer.Certifications = string.IsNullOrWhiteSpace(request.Certifications) ? null : request.Certifications.Trim();

        if (trainer.User != null)
        {
            if (!string.IsNullOrWhiteSpace(request.FullName))
                trainer.User.FullName = request.FullName.Trim();
            if (request.Phone != null)
                trainer.User.Phone = request.Phone;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToDto(trainer, includeContact: true);
    }

    public async Task<IEnumerable<TrainerAvailabilityDto>> GetTrainerAvailabilityAsync(Guid trainerId, DateTime? from = null, DateTime? to = null, CancellationToken cancellationToken = default)
    {
        var list = await _availabilityRepository.GetFilteredByTrainerAsync(trainerId, from, to, cancellationToken);
        return list.Select(a => new TrainerAvailabilityDto
        {
            Id = a.Id,
            TrainerId = a.TrainerId,
            StartAt = SchedulingHelpers.Utc(a.StartAt),
            EndAt = SchedulingHelpers.Utc(a.EndAt),
            IsBooked = a.IsBooked
        });
    }

    public async Task<TrainerAvailabilityDto> AddAvailabilityAsync(Guid userId, AvailabilityRequest request, CancellationToken cancellationToken = default)
    {
        var startUtc = SchedulingHelpers.Utc(request.StartAt);
        var endUtc = SchedulingHelpers.Utc(request.EndAt);

        if (startUtc >= endUtc)
            throw new ValidationException("Thời gian bắt đầu phải trước thời gian kết thúc.");

        if (startUtc < DateTime.UtcNow.AddHours(2))
            throw new ValidationException("Vui lòng tạo khung giờ rảnh trước giờ bắt đầu ít nhất 2 giờ.");

        var durationMinutes = (endUtc - startUtc).TotalMinutes;
        if (durationMinutes < 45 || durationMinutes > 120)
            throw new ValidationException("Thời lượng mỗi khung giờ PT phải từ 45 đến 120 phút.");

        var startVn = startUtc.Add(SchedulingHelpers.VietnamOffset);
        var endVn = endUtc.Add(SchedulingHelpers.VietnamOffset);
        if (startVn.Date != endVn.Date)
            throw new ValidationException("Khung giờ PT phải bắt đầu và kết thúc trong cùng một ngày.");

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var trainer = await _trainerRepository.GetByUserIdAsync(userId, ct)
                ?? throw new NotFoundException("Trainer profile not found.");

            var branch = await _branchRepository.GetByIdAsync(trainer.BranchId, ct);
            if (branch != null && (startVn.TimeOfDay < branch.OpenTime || endVn.TimeOfDay > branch.CloseTime))
            {
                throw new ValidationException(
                    $"Khung giờ PT phải nằm trong giờ mở cửa chi nhánh ({branch.OpenTime:hh\\:mm} - {branch.CloseTime:hh\\:mm}).");
            }

            var dayStartUtc = startVn.Date.Subtract(SchedulingHelpers.VietnamOffset);
            var dayEndUtc = startVn.Date.AddDays(1).Subtract(SchedulingHelpers.VietnamOffset);
            var sameDaySlots = await _availabilityRepository.GetByTrainerAndDateRangeAsync(
                trainer.Id, dayStartUtc, dayEndUtc, ct);
            if (sameDaySlots.Count() >= 8)
                throw new ValidationException("Mỗi ngày chỉ được tạo tối đa 8 khung giờ rảnh PT.");

            // Rule: Chặn tạo slot trùng với slot availability khác
            var hasConflictAvailability = await _availabilityRepository.HasConflictAsync(
                trainer.Id,
                startUtc,
                endUtc,
                excludeId: null,
                ct);

            if (hasConflictAvailability)
                throw new ValidationException("Khung giờ rảnh này bị trùng với một khung giờ rảnh khác của bạn.");

            // Rule cốt lõi: Chặn tạo slot rảnh trùng giờ dạy lớp nhóm được phân công (ClassSessions)
            var hasConflictClassSession = await _classSessionRepository.HasTrainerSessionConflictAsync(
                trainer.Id,
                startUtc,
                endUtc,
                excludeSessionId: null,
                ct);

            if (hasConflictClassSession)
                throw new ValidationException("Khung giờ này trùng với lịch dạy lớp nhóm được phân công của bạn.");

            var availability = new TrainerAvailability
            {
                TrainerId = trainer.Id,
                StartAt = startUtc,
                EndAt = endUtc,
                IsBooked = false
            };

            await _availabilityRepository.AddAsync(availability, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return new TrainerAvailabilityDto
            {
                Id = availability.Id,
                TrainerId = availability.TrainerId,
                StartAt = SchedulingHelpers.Utc(availability.StartAt),
                EndAt = SchedulingHelpers.Utc(availability.EndAt),
                IsBooked = availability.IsBooked
            };
        }, IsolationLevel.Serializable, cancellationToken);
    }

    public async Task DeleteAvailabilityAsync(Guid userId, Guid availabilityId, CancellationToken cancellationToken = default)
    {
        var trainer = await _trainerRepository.GetByUserIdAsync(userId, cancellationToken);
        if (trainer == null)
            throw new NotFoundException("Trainer profile not found.");

        var availability = await _availabilityRepository.GetByIdAndTrainerIdAsync(availabilityId, trainer.Id, cancellationToken);
        if (availability == null)
            throw new NotFoundException("Availability slot not found.");

        if (availability.IsBooked || await _bookingRepository.HasActiveByAvailabilityIdAsync(availability.Id, cancellationToken))
            throw new ValidationException("Không thể xóa khung giờ đã có học viên đặt lịch.");

        if (await _bookingRepository.HasAnyByAvailabilityIdAsync(availability.Id, cancellationToken))
        {
            availability.IsDeleted = true;
            _availabilityRepository.Update(availability);
        }
        else
        {
            _availabilityRepository.Delete(availability);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IEnumerable<TrainerScheduleItemDto>> GetMyScheduleAsync(Guid userId, DateTime? from = null, DateTime? to = null, CancellationToken cancellationToken = default)
    {
        var trainer = await _trainerRepository.GetByUserIdAsync(userId, cancellationToken);
        if (trainer == null)
            throw new NotFoundException("Trainer profile not found.");

        var schedule = new List<TrainerScheduleItemDto>();

        // 1. Buổi lớp nhóm (ClassSession)
        var sessions = await _classSessionRepository.GetByTrainerAndRangeAsync(trainer.Id, from, to, cancellationToken);
        foreach (var s in sessions)
        {
            schedule.Add(new TrainerScheduleItemDto
            {
                Id = s.Id,
                Type = "CLASS",
                Title = s.GymClass?.Name ?? "Lớp nhóm",
                StartAt = SchedulingHelpers.Utc(s.StartAt),
                EndAt = SchedulingHelpers.Utc(s.EndAt),
                Room = s.GymClass?.Room,
                Status = s.Status
            });
        }

        // 2. Lịch PT 1-kèm-1 (Bookings via TrainerAvailability)
        var ptBookings = await _bookingRepository.GetPtBookingsByTrainerIdAsync(trainer.Id, from, to, cancellationToken);
        foreach (var b in ptBookings)
        {
            schedule.Add(new TrainerScheduleItemDto
            {
                Id = b.Id,
                Type = "PT",
                Title = "Huấn luyện 1-kèm-1",
                StartAt = SchedulingHelpers.Utc(b.Availability!.StartAt),
                EndAt = SchedulingHelpers.Utc(b.Availability.EndAt),
                ClientName = b.Member?.User?.FullName ?? "Hội viên",
                ClientPhone = b.Member?.User?.Phone,
                Status = b.Status.ToString()
            });
        }

        return schedule.OrderBy(x => x.StartAt);
    }

    private static TrainerDto MapToDto(Trainer t, bool includeContact)
    {
        var reviews = t.Reviews?.ToList() ?? new List<Review>();
        var avg = reviews.Count > 0 ? reviews.Average(r => r.Rating) : 5.0;

        return new TrainerDto
        {
            Id = t.Id,
            UserId = t.UserId,
            BranchId = t.BranchId,
            FullName = t.User?.FullName ?? "HLV",
            Email = includeContact ? (t.User?.Email ?? string.Empty) : string.Empty,
            Phone = includeContact ? t.User?.Phone : null,
            BranchName = t.Branch?.Name,
            Specialty = t.Specialty,
            ExperienceYears = t.ExperienceYears,
            Bio = t.Bio,
            Certifications = t.Certifications,
            AverageRating = Math.Round(avg, 1),
            ReviewCount = reviews.Count,
            Availabilities = t.Availabilities?
                .Where(a => !a.IsDeleted)
                .Select(a => new TrainerAvailabilityDto
                {
                    Id = a.Id,
                    TrainerId = a.TrainerId,
                    StartAt = SchedulingHelpers.Utc(a.StartAt),
                    EndAt = SchedulingHelpers.Utc(a.EndAt),
                    IsBooked = a.IsBooked
                })
                .OrderBy(a => a.StartAt)
                .ToList() ?? new List<TrainerAvailabilityDto>()
        };
    }
}
