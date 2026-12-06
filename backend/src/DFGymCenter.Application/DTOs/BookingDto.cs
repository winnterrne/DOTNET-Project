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
    public string Status { get; set; } = string.Empty;
    public bool IsRefunded { get; set; }
    public bool IsTimely { get => IsRefunded; set => IsRefunded = value; }
    public bool QuotaRefunded { get => IsRefunded; set => IsRefunded = value; }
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

    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Color { get; set; } = "#7c5cff";
    public Guid? ClassId { get; set; }
    public Guid? AvailabilityId { get; set; }
    public Guid TrainerId { get; set; }
    public string Type { get; set; } = "Class";
    public bool CanCancel { get; set; }
    public bool IsCancelTimely { get; set; }
    public int CancelDeadlineHours { get; set; } = 4;
    public bool CanReview { get; set; }
    public bool IsReviewed { get; set; }
    public bool CheckedIn { get; set; }
    public string? Note { get; set; }
}

public class BookClassRequest
{
    public Guid ClassSessionId { get; set; }
}

public class RegisterClassResponseDto
{
    public string Outcome { get; set; } = "CONFIRMED";
    public string Message { get; set; } = string.Empty;
    public BookingDto? Booking { get; set; }
    public WaitlistEntryDto? WaitlistEntry { get; set; }
    public int? WaitlistPosition { get; set; }
}

public class MonthlyClassQuotaDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    public Guid? MembershipId { get; set; }
    public string? PlanName { get; set; }
    public string? MembershipStatus { get; set; }
    public int MaxBookingsPerMonth { get; set; }
    public int UsedBookings { get; set; }
    public int? RemainingBookings { get; set; }
    public bool IsUnlimited { get; set; }
}

public class MyScheduleSummaryDto
{
    public Guid? ActiveMembershipId { get; set; }
    public string? ActivePlanName { get; set; }
    public string? MembershipStatus { get; set; }
    public int PriorityLevel { get; set; }
    public int MaxBookingsPerMonth { get; set; }
    public int UsedBookingsThisMonth { get; set; }
    public int? RemainingBookingsThisMonth { get; set; }
    public bool IsUnlimitedBookingsThisMonth { get; set; }
    public int CurrentYear { get; set; }
    public int CurrentMonth { get; set; }
    public List<MonthlyClassQuotaDto> MonthlyQuotas { get; set; } = new();
    public int CancelDeadlineHours { get; set; } = 4;
    public int WaitlistCutoffHours { get; set; } = 8;
    public List<BookingDto> Bookings { get; set; } = new();
    public List<WaitlistEntryDto> WaitlistEntries { get; set; } = new();
}

public class CreateBookingReviewRequest
{
    public int Rating { get; set; } = 5;
    public string? Comment { get; set; }
}

public class BookingReviewDto
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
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
