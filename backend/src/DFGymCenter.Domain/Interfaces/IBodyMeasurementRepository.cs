using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface IBodyMeasurementRepository : IGenericRepository<BodyMeasurement>
{
    Task<BodyMeasurement?> GetLatestWithValuesByMemberIdAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);

    Task<decimal?> GetLatestMetricValueAsync(
        Guid memberId,
        IEnumerable<string> metricCodes,
        CancellationToken cancellationToken = default);
}
