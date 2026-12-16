using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface INutritionService
{
    /// <summary>Lấy chỉ số InBody mới nhất làm ngữ cảnh sinh thực đơn AI.</summary>
    Task<NutritionContextDto> GetNutritionContextAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Lấy lịch sử thực đơn dinh dưỡng 5 bữa đã lưu của hội viên.</summary>
    Task<IReadOnlyList<NutritionPlanDto>> GetMyNutritionPlansAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Tính toán BMR/TDEE/Macros và sinh thực đơn 5 bữa cá nhân hóa qua Gemini AI.</summary>
    Task<NutritionPlanDto> GenerateNutritionPlanAsync(Guid userId, GenerateNutritionRequest request, CancellationToken cancellationToken = default);
}
