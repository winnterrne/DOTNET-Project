using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[ApiController]
[Route("api/class-sessions")]
[Authorize]
public class ClassSessionsController : ApiControllerBase
{
    private readonly IGymClassService _gymClassService;

    public ClassSessionsController(IGymClassService gymClassService)
    {
        _gymClassService = gymClassService;
    }

    /// <summary>
    /// Lấy danh sách các buổi học trên toàn hệ thống (hỗ trợ lọc theo classId, branchId, trainerId, fromDate, toDate).
    /// Rất hữu ích cho FullCalendar (xem theo tuần/tháng).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<SessionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SessionDto>>> GetSessions(
        [FromQuery] Guid? classId,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? trainerId,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        CancellationToken cancellationToken)
    {
        var result = await _gymClassService.GetAllSessionsAsync(classId, branchId, trainerId, fromDate, toDate, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Cập nhật buổi học: đổi giờ / phân công HLV dạy thay / Admin hủy buổi học (tự động hoàn lượt cho hội viên và đóng waitlist).
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(typeof(SessionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SessionDto>> UpdateSession(Guid id, [FromBody] UpdateSessionRequest request, CancellationToken cancellationToken)
    {
        var result = await _gymClassService.UpdateSessionAsync(id, request, cancellationToken);
        return Ok(result);
    }
}

