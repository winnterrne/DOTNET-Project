using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface INutritionPlanRepository : IGenericRepository<NutritionPlan>
{
    Task<IReadOnlyList<NutritionPlan>> GetByMemberIdAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);
}
