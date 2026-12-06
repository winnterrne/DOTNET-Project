using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Application.Services.Implementations;

public class SystemSettingService : ISystemSettingService
{
    private readonly ISystemSettingRepository _settingRepo;
    private readonly IAppDbContext _context;

    public SystemSettingService(ISystemSettingRepository settingRepo, IAppDbContext context)
    {
        _settingRepo = settingRepo;
        _context = context;
    }

    public async Task<List<SystemSettingDto>> GetAllSettingsAsync(Guid? branchId = null, CancellationToken ct = default)
    {
        var items = await _settingRepo.GetAllWithBranchAsync(branchId, ct);
        return items.Select(MapToDto).ToList();
    }

    public async Task<List<SystemSettingDto>> UpdateSettingsAsync(Guid? updatedByUserId, UpdateSystemSettingsDto dto, CancellationToken ct = default)
    {
        if (dto.Settings == null || dto.Settings.Count == 0)
            throw new ValidationException("Danh sách tham số cập nhật không được rỗng.");

        foreach (var item in dto.Settings)
        {
            var key = (item.SettingKey ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(key))
                throw new ValidationException("SettingKey không được để trống.");

            if (item.SettingValue == null)
                throw new ValidationException($"Giá trị cho tham số '{key}' không được null.");

            var trimmedVal = item.SettingValue.Trim();
            if (trimmedVal.Length > 500)
                throw new ValidationException($"Giá trị của tham số '{key}' tối đa 500 ký tự.");

            var existing = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.SettingKey == key && s.BranchId == item.BranchId, ct);

            if (existing != null)
            {
                existing.SettingValue = trimmedVal;
                existing.UpdatedBy = updatedByUserId;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                _context.SystemSettings.Add(new SystemSetting
                {
                    BranchId = item.BranchId,
                    SettingKey = key,
                    SettingValue = trimmedVal,
                    DataType = int.TryParse(trimmedVal, out _) ? "INT" : "STRING",
                    UpdatedBy = updatedByUserId,
                    UpdatedAt = DateTime.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync(ct);
        return await GetAllSettingsAsync(null, ct);
    }

    public async Task<string> GetValueAsync(string key, string defaultValue = "", Guid? branchId = null, CancellationToken ct = default)
    {
        var setting = await _settingRepo.GetByKeyAsync(key, branchId, ct);
        return setting != null && !string.IsNullOrWhiteSpace(setting.SettingValue)
            ? setting.SettingValue
            : defaultValue;
    }

    public async Task<int> GetIntAsync(string key, int defaultValue, Guid? branchId = null, CancellationToken ct = default)
    {
        var raw = await GetValueAsync(key, string.Empty, branchId, ct);
        return int.TryParse(raw, out var parsed) ? parsed : defaultValue;
    }

    private static SystemSettingDto MapToDto(SystemSetting s) => new(
        s.Id,
        s.BranchId,
        s.Branch?.Name,
        s.SettingKey,
        s.SettingValue,
        s.DataType,
        s.Description,
        SchedulingHelpers.Utc(s.UpdatedAt)
    );
}
