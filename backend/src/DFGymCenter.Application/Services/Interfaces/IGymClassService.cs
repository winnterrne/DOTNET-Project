using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IGymClassService
{
    // DOTNET legacy endpoints
    Task<IReadOnlyList<ClassDto>> GetAllClassesAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<ClassDto> GetClassByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ClassDto> CreateClassAsync(CreateClassRequest request, CancellationToken cancellationToken = default);
    Task<ClassDto> UpdateClassAsync(Guid id, UpdateClassRequest request, CancellationToken cancellationToken = default);
    Task<GenerateSessionsResultDto> GenerateSessionsAsync(Guid classId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SessionDto>> GetClassSessionsAsync(Guid classId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SessionDto>> GetAllSessionsAsync(Guid? classId = null, Guid? branchId = null, Guid? trainerId = null, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<SessionDto> UpdateSessionAsync(Guid sessionId, UpdateSessionRequest request, CancellationToken cancellationToken = default);

    // OOAD rich endpoints
    Task<IReadOnlyList<GymClassDetailDto>> GetAllClassDetailsAsync(
        Guid? branchId = null,
        Guid? trainerId = null,
        CancellationToken cancellationToken = default);

    Task<GymClassDetailDto> GetClassDetailByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<GymClassDetailDto> CreateGymClassAsync(
        CreateGymClassRequest request,
        CancellationToken cancellationToken = default);

    Task<GymClassDetailDto> UpdateGymClassAsync(
        Guid id,
        UpdateGymClassRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteClassAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClassSessionDto>> GenerateSessionsAsync(
        Guid classId,
        GenerateSessionsRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClassSessionDto>> GetSessionsAsync(
        Guid? branchId = null,
        Guid? classId = null,
        Guid? trainerId = null,
        DateTime? from = null,
        DateTime? to = null,
        string? status = null,
        Guid? currentUserId = null,
        CancellationToken cancellationToken = default);

    Task<ClassSessionDetailDto> GetSessionDetailAsync(
        Guid sessionId,
        Guid? currentUserId = null,
        CancellationToken cancellationToken = default);

    Task<ClassSessionDto> RescheduleSessionAsync(
        Guid sessionId,
        RescheduleSessionRequest request,
        CancellationToken cancellationToken = default);

    Task<ClassSessionDto> CancelSessionAsync(
        Guid sessionId,
        CancelSessionRequest request,
        CancellationToken cancellationToken = default);
}
