using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IBodyMeasurementService
{
    /// <summary>Lấy danh sách các mốc đo InBody của hội viên theo thứ tự thời gian.</summary>
    Task<IEnumerable<BodyMeasurementDto>> GetMemberMeasurementsAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Tạo mới một mốc đo chỉ số cơ thể và tự động tính BMI.</summary>
    Task<BodyMeasurementDto> CreateMeasurementAsync(Guid userId, CreateBodyMeasurementRequest request, CancellationToken cancellationToken = default);
    /// <summary>Xóa một mốc đo cơ thể (không cho phép xóa mốc khởi điểm IsInitial).</summary>
    Task DeleteMeasurementAsync(Guid userId, Guid measurementId, CancellationToken cancellationToken = default);
    /// <summary>Phân tích thay đổi tỷ lệ mỡ và khối cơ (Body Recomposition) giữa các mốc đo.</summary>
    Task<BodyRecompositionDto> GetBodyRecompositionAnalysisAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Lấy danh sách các loại chỉ số đo cơ thể đang dùng.</summary>
    Task<IEnumerable<MetricTypeDto>> GetMetricTypesAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    /// <summary>Tạo mới loại chỉ số đo cơ thể mở rộng.</summary>
    Task<MetricTypeDto> CreateMetricTypeAsync(CreateUpdateMetricTypeRequest request, CancellationToken cancellationToken = default);
    /// <summary>Cập nhật thông tin loại chỉ số đo cơ thể.</summary>
    Task<MetricTypeDto> UpdateMetricTypeAsync(Guid id, CreateUpdateMetricTypeRequest request, CancellationToken cancellationToken = default);
}
