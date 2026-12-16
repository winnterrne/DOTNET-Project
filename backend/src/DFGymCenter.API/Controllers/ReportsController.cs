using DFGymCenter.Application.DTOs.Report;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Authorize(Roles = "ADMIN,Admin")]
public class ReportsController : ApiControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    /// <summary>Tổng hợp báo cáo doanh thu, hội viên, churn rate, lớp học, HLV và check-in cho Admin.</summary>
    [HttpGet("overview")]
    [ProducesResponseType(typeof(ReportOverviewDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ReportOverviewDto>> GetOverview(
        [FromQuery] Guid? branchId = null,
        [FromQuery] int months = 6,
        CancellationToken cancellationToken = default)
    {
        var data = await _reportService.GetOverviewAsync(branchId, months, cancellationToken);
        return Ok(data);
    }
}
