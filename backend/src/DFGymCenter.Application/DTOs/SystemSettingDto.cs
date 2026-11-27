namespace DFGymCenter.Application.DTOs;

public record SystemSettingDto(
    Guid Id,
    Guid? BranchId,
    string? BranchName,
    string SettingKey,
    string SettingValue,
    string DataType,
    string? Description,
    DateTime UpdatedAt
);

public record UpdateSystemSettingItemDto(
    string SettingKey,
    string SettingValue,
    Guid? BranchId = null
);

public record UpdateSystemSettingsDto(
    List<UpdateSystemSettingItemDto> Settings
);
