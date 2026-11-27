using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface ISystemSettingService
{
    Task<List<SystemSettingDto>> GetAllSettingsAsync(Guid? branchId = null, CancellationToken ct = default);
    Task<List<SystemSettingDto>> UpdateSettingsAsync(Guid? updatedByUserId, UpdateSystemSettingsDto dto, CancellationToken ct = default);
    Task<string> GetValueAsync(string key, string defaultValue = "", Guid? branchId = null, CancellationToken ct = default);
    Task<int> GetIntAsync(string key, int defaultValue, Guid? branchId = null, CancellationToken ct = default);
}
