using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IClassAttendanceService
{
    Task<IReadOnlyList<ClassSessionDto>> GetTrainerSessionsAsync(
        Guid currentUserId,
        string? filter = null,
        CancellationToken cancellationToken = default);

    Task<ClassSessionDetailDto> GetSessionDetailAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<ConfirmAttendanceResultDto> ConfirmAttendanceAsync(
        Guid sessionId,
        Guid currentUserId,
        string currentRole,
        ConfirmAttendanceRequest request,
        CancellationToken cancellationToken = default);

    Task<StandbyPromoteResultDto> StandbyPromoteWaitlistAsync(
        Guid sessionId,
        Guid waitlistEntryId,
        Guid currentUserId,
        string currentRole,
        CancellationToken cancellationToken = default);
}
