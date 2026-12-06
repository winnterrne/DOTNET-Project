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

    Task<IReadOnlyList<BodyMeasurement>> GetByMemberIdWithValuesAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);

    Task<BodyMeasurement?> GetByIdWithValuesAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<BodyMeasurement?> GetByIdAndMemberIdAsync(
        Guid measurementId,
        Guid memberId,
        CancellationToken cancellationToken = default);

    Task<bool> HasAnyForMemberAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BodyMeasurement>> GetInitialMeasurementsByMemberIdAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);
}
