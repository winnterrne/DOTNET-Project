using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[ApiController]
[Route("api/classes")]
public class ClassesController : ApiControllerBase
{
    private readonly IGymClassService _gymClassService;

    public ClassesController(IGymClassService gymClassService)
    {
        _gymClassService = gymClassService;
    }

    /// <summary>
    /// Lấy danh sách tất cả lớp học (hỗ trợ lọc theo BranchId).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ClassDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassDto>>> GetAllClasses([FromQuery] Guid? branchId, CancellationToken cancellationToken)
    {
        var result = await _gymClassService.GetAllClassesAsync(branchId, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Lấy thông tin chi tiết một lớp học theo ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ClassDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClassDto>> GetClassById(Guid id, CancellationToken cancellationToken)
    {
        var result = await _gymClassService.GetClassByIdAsync(id, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Tạo mới một lớp học định kỳ.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ClassDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ClassDto>> CreateClass([FromBody] CreateClassRequest request, CancellationToken cancellationToken)
    {
        var result = await _gymClassService.CreateClassAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetClassById), new { id = result.Id }, result);
    }

    /// <summary>
    /// Cập nhật thông tin lớp học (chỉ áp dụng cho các buổi học sinh sau này).
    /// </summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(ClassDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClassDto>> UpdateClass(Guid id, [FromBody] UpdateClassRequest request, CancellationToken cancellationToken)
    {
        var result = await _gymClassService.UpdateClassAsync(id, request, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Sinh các buổi học (ClassSessions) theo lịch lặp trước số tuần được cấu hình (CLASS_GENERATE_WEEKS_AHEAD).
    /// </summary>
    [HttpPost("{id:guid}/generate-sessions")]
    [ProducesResponseType(typeof(GenerateSessionsResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GenerateSessionsResultDto>> GenerateSessions(Guid id, CancellationToken cancellationToken)
    {
        var result = await _gymClassService.GenerateSessionsAsync(id, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Lấy danh sách các buổi học của một lớp (hỗ trợ lọc từ ngày đến ngày).
    /// </summary>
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
}
