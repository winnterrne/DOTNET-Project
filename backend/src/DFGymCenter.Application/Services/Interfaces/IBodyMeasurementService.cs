using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IBodyMeasurementService
{
    Task<IEnumerable<BodyMeasurementDto>> GetMemberMeasurementsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<BodyMeasurementDto> CreateMeasurementAsync(Guid userId, CreateBodyMeasurementRequest request, CancellationToken cancellationToken = default);
    Task DeleteMeasurementAsync(Guid userId, Guid measurementId, CancellationToken cancellationToken = default);
    Task<BodyRecompositionDto> GetBodyRecompositionAnalysisAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<MetricTypeDto>> GetMetricTypesAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<MetricTypeDto> CreateMetricTypeAsync(CreateUpdateMetricTypeRequest request, CancellationToken cancellationToken = default);
    Task<MetricTypeDto> UpdateMetricTypeAsync(Guid id, CreateUpdateMetricTypeRequest request, CancellationToken cancellationToken = default);
}
