namespace DFGymCenter.Application.DTOs;

public class ClassDto
{
    public Guid Id { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid TrainerId { get; set; }
    public string TrainerName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public int DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public int TotalSessionsCount { get; set; }
}

public class GymClassDto : ClassDto
{
}

public class CreateClassRequest
{
    public Guid BranchId { get; set; }
    public Guid TrainerId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public int Capacity { get; set; } = 20;
    /// <summary>
    /// Thứ trong tuần: 0 = Chủ nhật, 1 = Thứ 2, ..., 6 = Thứ 7.
    /// </summary>
    public int DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
}

public class UpdateClassRequest
{
    public Guid? BranchId { get; set; }
    public Guid? TrainerId { get; set; }
    public string? Name { get; set; }
    public string? Room { get; set; }
    public int? Capacity { get; set; }
    public int? DayOfWeek { get; set; }
    public TimeSpan? StartTime { get; set; }
    public TimeSpan? EndTime { get; set; }
}
