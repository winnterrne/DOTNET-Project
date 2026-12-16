namespace DFGymCenter.Application.Services.Interfaces;

public interface IBackgroundJobService
{
    /// <summary>Đóng và chuyển trạng thái hết hạn cho các lượt chờ vượt mốc cutoff trước giờ học.</summary>
    Task<int> ProcessWaitlistCutoffAsync(CancellationToken cancellationToken = default);
    /// <summary>Gửi thông báo nhắc lịch tập sắp diễn ra cho hội viên và HLV.</summary>
    Task<int> ProcessBookingRemindersAsync(CancellationToken cancellationToken = default);
    /// <summary>Sinh tự động các buổi học tuần tiếp theo cho các lớp nhóm đang hoạt động.</summary>
    Task<int> GenerateWeeklyClassSessionsAsync(CancellationToken cancellationToken = default);
}
