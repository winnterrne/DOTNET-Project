using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface ISystemSettingService
{
    /// <summary>Lấy toàn bộ tham số cấu hình hệ thống.</summary>
    Task<List<SystemSettingDto>> GetAllSettingsAsync(Guid? branchId = null, CancellationToken ct = default);
    /// <summary>Cập nhật giá trị các tham số cấu hình hệ thống.</summary>
    Task<List<SystemSettingDto>> UpdateSettingsAsync(Guid? updatedByUserId, UpdateSystemSettingsDto dto, CancellationToken ct = default);
    /// <summary>Đọc giá trị chuỗi của một tham số cấu hình theo khóa.</summary>
    Task<string> GetValueAsync(string key, string defaultValue = "", Guid? branchId = null, CancellationToken ct = default);
    /// <summary>Đọc giá trị số nguyên của một tham số cấu hình theo khóa.</summary>
    Task<int> GetIntAsync(string key, int defaultValue, Guid? branchId = null, CancellationToken ct = default);
}
