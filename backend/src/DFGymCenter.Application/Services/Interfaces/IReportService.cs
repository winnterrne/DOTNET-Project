using DFGymCenter.Application.DTOs.Report;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IReportService
{
    /// <summary>Tổng hợp báo cáo đa chiều (doanh thu, churn rate, sử dụng gói, check-in, lớp học và HLV).</summary>
    Task<ReportOverviewDto> GetOverviewAsync(Guid? branchId = null, int months = 6, CancellationToken cancellationToken = default);
}
