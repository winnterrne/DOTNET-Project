using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IFreezeRequestService
{
    Task<IReadOnlyList<FreezeRequestDto>> GetMyFreezeRequestsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<FreezeRequestDto>> GetAllFreezeRequestsAsync(
        Guid operatorUserId,
        string? operatorRole,
        string? status = null,
        Guid? branchId = null,
        CancellationToken cancellationToken = default);

    Task<FreezeRequestDto> CreateFreezeRequestAsync(
        Guid userId,
        CreateFreezeRequest request,
        CancellationToken cancellationToken = default);

    Task<FreezeRequestDto> HandleFreezeRequestAsync(
        Guid staffUserId,
        string? operatorRole,
        Guid freezeRequestId,
        HandleFreezeRequest request,
        CancellationToken cancellationToken = default);
}
