namespace DFGymCenter.Application.DTOs;

public record GymRuleDto(
    Guid Id,
    Guid? BranchId,
    string? BranchName,
    string Title,
    string Content,
    string Category,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

public record CreateGymRuleDto(
    Guid? BranchId,
    string Title,
    string Content,
    string Category = "GENERAL",
    bool IsActive = true
);

public record UpdateGymRuleDto(
    Guid? BranchId,
    string Title,
    string Content,
    string Category = "GENERAL",
    bool IsActive = true
);
