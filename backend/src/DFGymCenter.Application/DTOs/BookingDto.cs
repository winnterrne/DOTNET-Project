using DFGymCenter.Domain.Enums;

namespace DFGymCenter.Application.DTOs;

public class ClassBookingRequest
{
    public Guid ClassSessionId { get; set; }
    public Guid? MemberId { get; set; }
    public Guid? MembershipId { get; set; }
}

public class BookingResultDto
{
    public Guid? BookingId { get; set; }
    public Guid? WaitlistEntryId { get; set; }
    public bool IsWaitlist { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public int? WaitlistPosition { get; set; }
    public BookingDto? Booking { get; set; }
}

public class CancelBookingResultDto
{
    public Guid BookingId { get; set; }
    public bool IsRefunded { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool PromotedWaitlist { get; set; }
    public string? PromotedMemberName { get; set; }
}

public class BookingDto
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public string MemberName { get; set; } = string.Empty;
    public Guid MembershipId { get; set; }
    public string MembershipPlanName { get; set; } = string.Empty;
    public string BookingType { get; set; } = "Class";
    public Guid? ClassSessionId { get; set; }
    public string? ClassName { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public string? Room { get; set; }
    public string? TrainerName { get; set; }
    public DateTime? StartAt { get; set; }
    public DateTime? EndAt { get; set; }
    public string Status { get; set; } = "Confirmed";
    public DateTime CreatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
}

public class MyScheduleItemDto
{
    public Guid Id { get; set; }
    public Guid? BookingId { get; set; }
    public Guid? WaitlistEntryId { get; set; }
    public string Type { get; set; } = "Class"; // "Class", "PersonalTrainer", "Waitlist"
    public string Title { get; set; } = string.Empty;
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public string TrainerName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool CanCancel { get; set; }
    public bool IsRefundable { get; set; }
    public int? WaitlistPriority { get; set; }
    public int? WaitlistPosition { get; set; }
}
