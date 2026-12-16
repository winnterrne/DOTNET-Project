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

    /// <summary>Lấy danh sách tất cả lớp học nhóm (hỗ trợ lọc theo chi nhánh, HLV).</summary>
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

    /// <summary>Xem chi tiết một lớp học nhóm theo mã.</summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(GymClassDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GymClassDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var gymClass = await _gymClassService.GetClassDetailByIdAsync(id, cancellationToken);
        return Ok(gymClass);
    }

    /// <summary>Tạo mới lớp học nhóm định kỳ (Admin).</summary>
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

    /// <summary>Cập nhật thông tin lớp học nhóm (Admin).</summary>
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

    /// <summary>Xóa lớp học nhóm và hủy các buổi học chưa diễn ra (Admin).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "ADMIN,Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _gymClassService.DeleteClassAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Sinh tự động các buổi học tuần cho lớp học nhóm.</summary>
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

    /// <summary>Lấy danh sách các buổi học của một lớp cụ thể.</summary>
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

    /// <summary>Tìm kiếm danh sách các buổi học nhóm theo bộ lọc chi nhánh, HLV, thời gian.</summary>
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

    /// <summary>Xem chi tiết một buổi học cùng danh sách học viên và hàng chờ.</summary>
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

    /// <summary>Lấy danh sách các buổi lớp nhóm được phân công cho HLV hiện tại.</summary>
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

    /// <summary>Dời giờ, đổi phòng hoặc đổi HLV dạy thay cho một buổi học (Admin).</summary>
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

    /// <summary>Hủy buổi học, hoàn lượt cho hội viên và gửi thông báo (Admin).</summary>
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

    /// <summary>Xác nhận điểm danh Có mặt / Vắng mặt cho học viên trong buổi học.</summary>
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

    /// <summary>Chốt và hết hạn các lượt chờ vượt mốc cutoff trước giờ học.</summary>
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
