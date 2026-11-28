using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IGymClassService
{
    Task<IReadOnlyList<ClassDto>> GetAllClassesAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<ClassDto> GetClassByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ClassDto> CreateClassAsync(CreateClassRequest request, CancellationToken cancellationToken = default);
    Task<ClassDto> UpdateClassAsync(Guid id, UpdateClassRequest request, CancellationToken cancellationToken = default);
    Task<GenerateSessionsResultDto> GenerateSessionsAsync(Guid classId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SessionDto>> GetClassSessionsAsync(Guid classId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SessionDto>> GetAllSessionsAsync(Guid? classId = null, Guid? branchId = null, Guid? trainerId = null, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<SessionDto> UpdateSessionAsync(Guid sessionId, UpdateSessionRequest request, CancellationToken cancellationToken = default);
}

