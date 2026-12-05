using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IFreezeRequestService
{
    Task<IReadOnlyList<FreezeRequestDto>> GetMyFreezeRequestsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<FreezeRequestDto>> GetAllFreezeRequestsAsync(
        string? status = null,
        Guid? branchId = null,
        Guid? staffUserId = null,
        CancellationToken cancellationToken = default);

    Task<FreezeRequestDto> CreateFreezeRequestAsync(
        Guid userId,
        CreateFreezeRequest request,
        CancellationToken cancellationToken = default);

    Task<FreezeRequestDto> HandleFreezeRequestAsync(
        Guid staffUserId,
        Guid freezeRequestId,
        HandleFreezeRequest request,
        CancellationToken cancellationToken = default);
}
