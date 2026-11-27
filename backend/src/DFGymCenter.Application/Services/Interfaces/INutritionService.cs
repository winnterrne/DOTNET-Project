using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface INutritionService
{
    Task<NutritionContextDto> GetNutritionContextAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NutritionPlanDto>> GetMyNutritionPlansAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<NutritionPlanDto> GenerateNutritionPlanAsync(Guid userId, GenerateNutritionRequest request, CancellationToken cancellationToken = default);
}
