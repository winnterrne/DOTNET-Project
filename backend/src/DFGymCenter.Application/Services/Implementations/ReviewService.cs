using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;

namespace DFGymCenter.Application.Services.Implementations;

public class ReviewService : IReviewService
{
    private readonly IReviewRepository _reviewRepository;
    private readonly ITrainerRepository _trainerRepository;
    private readonly IGymClassRepository _gymClassRepository;
    private readonly IMemberRepository _memberRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly IUnitOfWork _unitOfWork;

    public ReviewService(
        IReviewRepository reviewRepository,
        ITrainerRepository trainerRepository,
        IGymClassRepository gymClassRepository,
        IMemberRepository memberRepository,
        IBookingRepository bookingRepository,
        IUnitOfWork unitOfWork)
    {
        _reviewRepository = reviewRepository;
        _trainerRepository = trainerRepository;
        _gymClassRepository = gymClassRepository;
        _memberRepository = memberRepository;
        _bookingRepository = bookingRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<TrainerReviewSummaryDto> GetTrainerReviewsAsync(Guid trainerId, CancellationToken cancellationToken = default)
    {
        var trainer = await _trainerRepository.GetWithDetailsAsync(trainerId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy Huấn luyện viên.");

        var reviews = await _reviewRepository.GetByTrainerIdWithDetailsAsync(trainer.Id, cancellationToken);
        return BuildTrainerSummary(trainer, reviews);
    }

    public async Task<ClassReviewSummaryDto> GetClassReviewsAsync(Guid classId, CancellationToken cancellationToken = default)
    {
        var gymClass = await _gymClassRepository.GetByIdWithDetailsAsync(classId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy lớp học nhóm.");

        var reviews = await _reviewRepository.GetByClassIdWithDetailsAsync(gymClass.Id, cancellationToken);
        var (dist, avg, mapped) = BuildReviewStats(reviews, null, gymClass.Name);

        return new ClassReviewSummaryDto
        {
            ClassId = gymClass.Id,
            ClassName = gymClass.Name,
            AverageRating = avg,
            TotalReviews = reviews.Count,
            RatingDistribution = dist,
            Reviews = mapped
        };
    }

    public async Task<TrainerReviewSummaryDto> GetMyTrainerReviewsAsync(Guid trainerUserId, CancellationToken cancellationToken = default)
    {
        var trainer = await _trainerRepository.GetByUserIdAsync(trainerUserId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy hồ sơ HLV.");

        var reviews = await _reviewRepository.GetByTrainerIdWithDetailsAsync(trainer.Id, cancellationToken);
        return BuildTrainerSummary(trainer, reviews);
    }

    public async Task<ReviewDto> SubmitReviewAsync(Guid userId, CreateReviewRequest request, CancellationToken cancellationToken = default)
    {
        var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy thông tin hội viên.");

        if (request.Rating < 1 || request.Rating > 5)
            throw new ValidationException("Số sao đánh giá phải từ 1 đến 5 sao.");

        if (!request.BookingId.HasValue || request.BookingId.Value == Guid.Empty)
            throw new ValidationException("Vui lòng chọn buổi tập đã tham gia để đánh giá.");

        var booking = await _bookingRepository.GetByIdWithDetailsAsync(request.BookingId.Value, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy lượt đặt lịch cần đánh giá.");

        if (booking.MemberId != member.Id)
            throw new UnauthorizedAccessException("Bạn chỉ có thể đánh giá buổi tập của chính mình.");

        if (booking.Status != Domain.Enums.BookingStatus.Attended)
            throw new ValidationException("Chỉ được đánh giá sau khi đã được xác nhận tham gia buổi tập.");

        if (booking.Review != null)
            throw new ValidationException("Bạn đã đánh giá buổi tập này trước đó.");

        Guid? trainerId = booking.Availability?.TrainerId ?? booking.ClassSession?.TrainerId;
        Guid? classId = booking.ClassSession?.ClassId;

        var review = new Review
        {
            MemberId = member.Id,
            TrainerId = trainerId,
            ClassId = classId,
            BookingId = booking.Id,
            Rating = request.Rating,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await _reviewRepository.AddAsync(review, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        string? trainerName = null;
        if (trainerId.HasValue)
        {
            var tr = await _trainerRepository.GetWithDetailsAsync(trainerId.Value, cancellationToken);
            trainerName = tr?.User?.FullName;
        }

        return new ReviewDto
        {
            Id = review.Id,
            MemberId = member.Id,
            MemberName = member.User.FullName,
            TrainerId = trainerId,
            TrainerName = trainerName,
            BookingId = request.BookingId,
            ClassId = classId,
            ClassName = booking.ClassSession?.GymClass?.Name,
            Rating = review.Rating,
            Comment = review.Comment,
            TargetType = classId.HasValue ? "class" : "trainer",
            CreatedAt = review.CreatedAt
        };
    }

    private static TrainerReviewSummaryDto BuildTrainerSummary(Trainer trainer, IReadOnlyList<Review> reviews)
    {
        var (dist, avg, mapped) = BuildReviewStats(reviews, trainer.User?.FullName, null);
        return new TrainerReviewSummaryDto
        {
            TrainerId = trainer.Id,
            TrainerName = trainer.User?.FullName ?? "HLV",
            AverageRating = avg,
            TotalReviews = reviews.Count,
            RatingDistribution = dist,
            Reviews = mapped
        };
    }

    private static (Dictionary<int, int> Dist, double Avg, List<ReviewDto> Reviews) BuildReviewStats(
        IReadOnlyList<Review> reviews,
        string? defaultTrainerName,
        string? defaultClassName)
    {
        var dist = new Dictionary<int, int>
        {
            { 5, 0 }, { 4, 0 }, { 3, 0 }, { 2, 0 }, { 1, 0 }
        };

        foreach (var r in reviews)
        {
            if (dist.ContainsKey(r.Rating))
                dist[r.Rating]++;
            else
                dist[r.Rating] = 1;
        }

        var avg = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.Rating), 2) : 5.0;

        var mapped = reviews.Select(r => new ReviewDto
        {
            Id = r.Id,
            MemberId = r.MemberId,
            MemberName = r.Member?.User?.FullName ?? "Hội viên",
            TrainerId = r.TrainerId,
            TrainerName = r.Trainer?.User?.FullName ?? defaultTrainerName,
            BookingId = r.BookingId,
            ClassId = r.ClassId,
            ClassName = r.GymClass?.Name ?? defaultClassName,
            Rating = r.Rating,
            Comment = r.Comment,
            TargetType = r.ClassId.HasValue ? "class" : "trainer",
            CreatedAt = r.CreatedAt
        }).ToList();

        return (dist, avg, mapped);
    }
}
