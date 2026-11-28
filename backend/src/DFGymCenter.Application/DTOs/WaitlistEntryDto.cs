namespace DFGymCenter.Application.DTOs;

public class WaitlistEntryDto
{
    public Guid Id { get; set; }
    public Guid ClassSessionId { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public Guid MemberId { get; set; }
    public string MemberName { get; set; } = string.Empty;
    public int PriorityLevel { get; set; } = 1;
    public DateTime RegisteredAt { get; set; }
    public string Status { get; set; } = "WAITING";
}
