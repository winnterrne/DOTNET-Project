using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IReviewService
{
    /// <summary>Lấy thống kê điểm sao và đánh giá của một huấn luyện viên.</summary>
    Task<TrainerReviewSummaryDto> GetTrainerReviewsAsync(Guid trainerId, CancellationToken cancellationToken = default);
    /// <summary>Lấy thống kê điểm sao và đánh giá của một lớp học nhóm.</summary>
    Task<ClassReviewSummaryDto> GetClassReviewsAsync(Guid classId, CancellationToken cancellationToken = default);
    /// <summary>Lấy tổng hợp đánh giá từ học viên dành cho HLV đang đăng nhập.</summary>
    Task<TrainerReviewSummaryDto> GetMyTrainerReviewsAsync(Guid trainerUserId, CancellationToken cancellationToken = default);
    /// <summary>Lưu đánh giá 1--5 sao và nhận xét cho buổi tập đã tham gia.</summary>
    Task<ReviewDto> SubmitReviewAsync(Guid userId, CreateReviewRequest request, CancellationToken cancellationToken = default);
}
