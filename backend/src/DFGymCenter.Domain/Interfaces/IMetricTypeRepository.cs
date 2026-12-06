using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IMetricTypeRepository : IGenericRepository<MetricType>
{
    Task<IReadOnlyList<MetricType>> GetActiveOrderedAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MetricType>> GetAllOrderedAsync(CancellationToken cancellationToken = default);
}

