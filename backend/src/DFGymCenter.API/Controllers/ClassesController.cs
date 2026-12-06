using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/classes")]
public class ClassesController : ApiControllerBase
{
    private readonly IGymClassService _gymClassService;
    private readonly IClassAttendanceService _attendanceService;
    private readonly IClassBookingService _classBookingService;

    public ClassesController(
        IGymClassService gymClassService,
        IClassAttendanceService attendanceService,
        IClassBookingService classBookingService)
    {
        _gymClassService = gymClassService;
        _attendanceService = attendanceService;
        _classBookingService = classBookingService;
    }

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<GymClassDetailDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<GymClassDetailDto>>> GetAll(
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? trainerId,
        CancellationToken cancellationToken)
    {
        var classes = await _gymClassService.GetAllClassDetailsAsync(branchId, trainerId, cancellationToken);
        return Ok(classes);
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(GymClassDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GymClassDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var gymClass = await _gymClassService.GetClassDetailByIdAsync(id, cancellationToken);
        return Ok(gymClass);
    }

    [HttpPost]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(typeof(GymClassDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<GymClassDetailDto>> Create(
        [FromBody] CreateGymClassRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _gymClassService.CreateGymClassAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(typeof(GymClassDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GymClassDetailDto>> Update(
        Guid id,
        [FromBody] UpdateGymClassRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _gymClassService.UpdateGymClassAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _gymClassService.DeleteClassAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/generate-sessions")]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<ClassSessionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassSessionDto>>> GenerateSessions(
        Guid id,
        [FromBody] GenerateSessionsRequest? request,
        CancellationToken cancellationToken)
    {
        var sessions = await _gymClassService.GenerateSessionsAsync(
            id, request ?? new GenerateSessionsRequest(), cancellationToken);
        return Ok(sessions);
    }

    [HttpGet("{id:guid}/sessions")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ClassSessionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassSessionDto>>> GetClassSessions(
        Guid id,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var sessions = await _gymClassService.GetSessionsAsync(
            null, id, null, from ?? fromDate, to ?? toDate, status, userId, cancellationToken);
        return Ok(sessions);
    }

    [HttpGet("sessions")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ClassSessionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassSessionDto>>> GetSessions(
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? classId,
        [FromQuery] Guid? trainerId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var sessions = await _gymClassService.GetSessionsAsync(
            branchId, classId, trainerId, from, to, status, userId, cancellationToken);
        return Ok(sessions);
    }

    [HttpGet("sessions/{sessionId:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ClassSessionDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ClassSessionDetailDto>> GetSessionDetail(
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var detail = await _gymClassService.GetSessionDetailAsync(sessionId, userId, cancellationToken);
        var isAdminOrStaff = User.IsInRole("ADMIN") || User.IsInRole("Admin")
            || User.IsInRole("STAFF") || User.IsInRole("Staff");
        var isAssignedTrainer = (User.IsInRole("TRAINER") || User.IsInRole("Trainer"))
            && userId.HasValue
            && detail.TrainerUserId == userId.Value;

        if (!isAdminOrStaff && !isAssignedTrainer)
        {
            detail.Roster.Clear();
            detail.Waitlist.Clear();
        }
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

    [HttpPut("sessions/{sessionId:guid}/reschedule")]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(typeof(ClassSessionDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ClassSessionDto>> RescheduleSession(
        Guid sessionId,
        [FromBody] RescheduleSessionRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _gymClassService.RescheduleSessionAsync(sessionId, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("sessions/{sessionId:guid}/cancel")]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(typeof(ClassSessionDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ClassSessionDto>> CancelSession(
        Guid sessionId,
        [FromBody] CancelSessionRequest? request,
        CancellationToken cancellationToken)
    {
        var updated = await _gymClassService.CancelSessionAsync(
            sessionId, request ?? new CancelSessionRequest(), cancellationToken);
        return Ok(updated);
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

    /// <summary>
    /// Option A (III.4): HLV đôn học viên từ danh sách chờ (Standby) vào chỗ trống / chỗ NoShow khi điểm danh.
    /// Yêu cầu học viên hàng chờ đã check-in tại chi nhánh hôm nay.
    /// </summary>
    [HttpPost("sessions/{sessionId:guid}/waitlist/{waitlistEntryId:guid}/standby-promote")]
    [Authorize(Roles = "TRAINER,ADMIN,Trainer,Admin")]
    [ProducesResponseType(typeof(StandbyPromoteResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StandbyPromoteResultDto>> StandbyPromoteWaitlist(
        Guid sessionId,
        Guid waitlistEntryId,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
            return Unauthorized(new { message = "Vui lòng đăng nhập với tài khoản Huấn luyện viên." });

        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? "TRAINER";
        var result = await _attendanceService.StandbyPromoteWaitlistAsync(
            sessionId, waitlistEntryId, userId.Value, role, cancellationToken);
        return Ok(result);
    }

    [HttpPost("sessions/process-waitlist-cutoff")]
    [Authorize(Roles = "ADMIN,STAFF,TRAINER,Admin,Staff,Trainer")]
    public async Task<ActionResult> ProcessWaitlistCutoff(CancellationToken cancellationToken)
    {
        var expiredCount = await _classBookingService.ProcessWaitlistCutoffAsync(cancellationToken);
        return Ok(new
        {
            expiredCount,
            message = $"Đã đóng {expiredCount} lượt chờ tại các lớp vượt mốc cutoff."
        });
    }

    private Guid? GetCurrentUserId()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? User.FindFirstValue("id");
        return Guid.TryParse(userIdStr, out var id) ? id : null;
    }
}
