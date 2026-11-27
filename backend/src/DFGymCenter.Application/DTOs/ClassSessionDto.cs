namespace DFGymCenter.Application.DTOs;

public class SessionDto
{
    public Guid Id { get; set; }
    public Guid ClassId { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public Guid TrainerId { get; set; }
    public string TrainerName { get; set; } = string.Empty;
    public DateTime SessionDate { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public string Status { get; set; } = "SCHEDULED";
    public int Capacity { get; set; }
    public int BookedCount { get; set; }
    public int WaitlistCount { get; set; }
}

public class ClassSessionDto : SessionDto
{
}

public class UpdateSessionRequest
{
    public DateTime? StartAt { get; set; }
    public DateTime? EndAt { get; set; }
    public Guid? TrainerId { get; set; }
    public bool? Cancel { get; set; }
    public string? CancelReason { get; set; }
}

public class GenerateSessionsResultDto
{
    public int GeneratedCount { get; set; }
    public DateTime GeneratedUpTo { get; set; }
    public IReadOnlyList<SessionDto> GeneratedSessions { get; set; } = new List<SessionDto>();
    public IReadOnlyList<string> ConflictsSkipped { get; set; } = new List<string>();
}
