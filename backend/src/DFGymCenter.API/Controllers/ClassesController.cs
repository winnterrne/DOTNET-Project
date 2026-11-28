using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[ApiController]
[Route("api/classes")]
public class ClassesController : ApiControllerBase
{
    private readonly IGymClassService _gymClassService;
    private readonly IClassAttendanceService _attendanceService;

    public ClassesController(IGymClassService gymClassService, IClassAttendanceService attendanceService)
    {
        _gymClassService = gymClassService;
        _attendanceService = attendanceService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ClassDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassDto>>> GetAllClasses([FromQuery] Guid? branchId, CancellationToken cancellationToken)
    {
        var result = await _gymClassService.GetAllClassesAsync(branchId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ClassDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClassDto>> GetClassById(Guid id, CancellationToken cancellationToken)
    {
        var result = await _gymClassService.GetClassByIdAsync(id, cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [ProducesResponseType(typeof(ClassDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ClassDto>> CreateClass([FromBody] CreateClassRequest request, CancellationToken cancellationToken)
    {
        var result = await _gymClassService.CreateClassAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetClassById), new { id = result.Id }, result);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(ClassDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClassDto>> UpdateClass(Guid id, [FromBody] UpdateClassRequest request, CancellationToken cancellationToken)
    {
        var result = await _gymClassService.UpdateClassAsync(id, request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/generate-sessions")]
    [ProducesResponseType(typeof(GenerateSessionsResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GenerateSessionsResultDto>> GenerateSessions(Guid id, CancellationToken cancellationToken)
    {
        var result = await _gymClassService.GenerateSessionsAsync(id, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}/sessions")]
    [ProducesResponseType(typeof(IReadOnlyList<SessionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<SessionDto>>> GetClassSessions(
        Guid id,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        CancellationToken cancellationToken)
    {
        var result = await _gymClassService.GetClassSessionsAsync(id, fromDate, toDate, cancellationToken);
        return Ok(result);
    }

    [HttpGet("sessions/{sessionId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ClassSessionDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ClassSessionDetailDto>> GetSessionDetail(
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var detail = await _attendanceService.GetSessionDetailAsync(sessionId, cancellationToken);
        return Ok(detail);
    }

    [HttpGet("trainer/my-sessions")]
    [Authorize(Roles = "TRAINER,ADMIN,Trainer,Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<ClassSessionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassSessionDto>>> GetTrainerSessions(
        [FromQuery] string? filter,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập với tài khoản Huấn luyện viên." });

        var sessions = await _attendanceService.GetTrainerSessionsAsync(userId.Value, filter, cancellationToken);
        return Ok(sessions);
    }

    [HttpPost("sessions/{sessionId:guid}/attendance")]
    [Authorize(Roles = "TRAINER,ADMIN,Trainer,Admin")]
    [ProducesResponseType(typeof(ConfirmAttendanceResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConfirmAttendanceResultDto>> ConfirmAttendance(
        Guid sessionId,
        [FromBody] ConfirmAttendanceRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập với tài khoản Huấn luyện viên." });

        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? "TRAINER";
        var result = await _attendanceService.ConfirmAttendanceAsync(
            sessionId, userId.Value, role, request, cancellationToken);
        return Ok(result);
    }

    private Guid? GetCurrentUserId()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? User.FindFirstValue("id");
        return Guid.TryParse(userIdStr, out var id) ? id : null;
    }
}
