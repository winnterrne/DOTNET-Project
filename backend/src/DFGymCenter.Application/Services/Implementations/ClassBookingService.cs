using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

using INotificationService = DFGymCenter.Application.Common.Interfaces.INotificationService;

namespace DFGymCenter.Application.Services.Implementations;

public class ClassBookingService : IClassBookingService
{
    private readonly IBookingRepository _bookingRepository;
    private readonly IWaitlistRepository _waitlistRepository;
    private readonly IPTBookingService _ptBookingService;
    private readonly INotificationService _notificationService;
    private readonly IAppDbContext _context;
    private readonly IUnitOfWork _unitOfWork;

    public ClassBookingService(
        IBookingRepository bookingRepository,
        IWaitlistRepository waitlistRepository,
        IPTBookingService ptBookingService,
        INotificationService notificationService,
        IAppDbContext context,
        IUnitOfWork unitOfWork)
    {
        _bookingRepository = bookingRepository;
        _waitlistRepository = waitlistRepository;
        _ptBookingService = ptBookingService;
        _notificationService = notificationService;
        _context = context;
        _unitOfWork = unitOfWork;
    }

    public async Task<BookingResultDto> BookClassAsync(ClassBookingRequest request, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        // 1. Xác định thông tin Hội viên
        var member = await ResolveMemberAsync(request.MemberId, currentUserId, cancellationToken);

        // 2. Lấy thông tin Buổi học
        var session = await _context.ClassSessions
            .Include(cs => cs.GymClass)
                .ThenInclude(gc => gc.Branch)
            .Include(cs => cs.Trainer)
                .ThenInclude(t => t.User)
            .FirstOrDefaultAsync(cs => cs.Id == request.ClassSessionId, cancellationToken);

        if (session == null)
        {
            throw new NotFoundException($"Không tìm thấy buổi học với mã: {request.ClassSessionId}");
        }

        if (session.Status == "CANCELLED")
        {
            throw new ValidationException("Buổi học này đã bị hủy bởi trung tâm, không thể đặt chỗ.");
        }

        if (session.StartAt <= DateTime.UtcNow)
        {
            throw new ValidationException("Không thể đặt chỗ cho buổi học đã bắt đầu hoặc đã qua.");
        }

        // 3. Kiểm tra xem hội viên đã đặt chỗ hoặc đã trong hàng chờ chưa
        bool hasActiveBooking = await _bookingRepository.HasActiveBookingForSessionAsync(member.Id, session.Id, cancellationToken);
        if (hasActiveBooking)
        {
            throw new ValidationException("Bạn đã đặt chỗ cho buổi học này rồi.");
        }

        bool isInWaitlist = await _waitlistRepository.IsMemberInWaitlistAsync(member.Id, session.Id, cancellationToken);
        if (isInWaitlist)
        {
            throw new ValidationException("Bạn đã có trong danh sách chờ của buổi học này rồi.");
        }

        // 4. Kiểm tra gói tập hợp lệ (IsActiveOn, Freeze, CanAccessBranch, Max_Bookings_Per_Month)
        var eligibleMembership = await FindEligibleMembershipAsync(member.Id, session, request.MembershipId, cancellationToken);

        // 5. Kiểm tra sức chứa lớp học: Lớp đầy → Waitlist_Entries (Priority_Level giảm dần, Registered_At tăng dần)
        int currentConfirmedCount = await _bookingRepository.CountConfirmedBySessionAsync(session.Id, cancellationToken);

        if (currentConfirmedCount < session.GymClass.Capacity)
        {
            // Sức chứa còn trống -> Đặt chỗ chính thức (CONFIRMED)
            var booking = new Booking
            {
                MemberId = member.Id,
                MembershipId = eligibleMembership.Id,
                Type = BookingType.Class,
                ClassSessionId = session.Id,
                Status = BookingStatus.Confirmed,
                CreatedAt = DateTime.UtcNow
            };

            // Trừ 1 lượt tập
            eligibleMembership.RemainingSessions -= 1;

            await _bookingRepository.AddAsync(booking, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // Gửi thông báo đặt chỗ thành công
            await _notificationService.SendNotificationAsync(
                member.UserId,
                "Đặt chỗ thành công!",
                $"Bạn đã đặt chỗ thành công lớp '{session.GymClass.Name}' vào lúc {session.StartAt:dd/MM/yyyy HH:mm} tại phòng {session.GymClass.Room} ({session.GymClass.Branch.Name}).",
                "SUCCESS",
                "Booking",
                booking.Id,
                cancellationToken);

            return new BookingResultDto
            {
                BookingId = booking.Id,
                IsWaitlist = false,
                Status = "CONFIRMED",
                Message = "Đặt chỗ buổi học thành công!",
                Booking = MapToBookingDto(booking, member, eligibleMembership, session)
            };
        }
        else
        {
            // Lớp đã đầy -> Đưa vào danh sách chờ Waitlist_Entries
            int priorityLevel = eligibleMembership.Plan.PriorityLevel > 0 ? eligibleMembership.Plan.PriorityLevel : 1;
            var waitlistEntry = new WaitlistEntry
            {
                ClassSessionId = session.Id,
                MemberId = member.Id,
                PriorityLevel = priorityLevel,
                RegisteredAt = DateTime.UtcNow,
                Status = "WAITING"
            };

            await _waitlistRepository.AddAsync(waitlistEntry, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // Tính vị trí trong hàng chờ (PriorityLevel giảm dần, RegisteredAt tăng dần)
            int position = await _waitlistRepository.GetWaitlistPositionAsync(session.Id, priorityLevel, waitlistEntry.RegisteredAt, cancellationToken);

            // Gửi thông báo đã vào hàng chờ
            await _notificationService.SendNotificationAsync(
                member.UserId,
                "Đã vào danh sách chờ",
                $"Lớp '{session.GymClass.Name}' lúc {session.StartAt:dd/MM/yyyy HH:mm} hiện đã đủ sĩ số. Bạn đang ở vị trí #{position} trong danh sách chờ. Nếu có người hủy, hệ thống sẽ tự động đôn bạn lên.",
                "INFO",
                "WaitlistEntry",
                waitlistEntry.Id,
                cancellationToken);

            return new BookingResultDto
            {
                WaitlistEntryId = waitlistEntry.Id,
                IsWaitlist = true,
                Status = "WAITING",
                WaitlistPosition = position,
                Message = $"Lớp học đã đủ sĩ số ({session.GymClass.Capacity}/{session.GymClass.Capacity}). Bạn đã được đưa vào danh sách chờ ở vị trí #{position}."
            };
        }
    }

    public async Task<CancelBookingResultDto> CancelBookingAsync(Guid bookingId, Guid currentUserId, string? reason = null, CancellationToken cancellationToken = default)
    {
        var booking = await _bookingRepository.GetByIdWithDetailsAsync(bookingId, cancellationToken);
        if (booking == null)
        {
            throw new NotFoundException($"Không tìm thấy lượt đặt chỗ với mã: {bookingId}");
        }

        // Cổng hủy duy nhất: Nếu là PT -> chuyển sang IPTBookingService
        if (booking.Type == BookingType.PersonalTrainer)
        {
            await _ptBookingService.CancelPTBookingAsync(bookingId, currentUserId, reason, cancellationToken);
            return new CancelBookingResultDto
            {
                BookingId = bookingId,
                IsRefunded = true,
                Message = "Buổi tập PT đã được hủy thành công và hoàn lại lượt.",
                PromotedWaitlist = false
            };
        }

        // Nếu là CLASS -> Xử lý trực tiếp
        if (booking.Status == BookingStatus.Cancelled)
        {
            throw new ValidationException("Lượt đặt chỗ này đã bị hủy trước đó.");
        }

        var session = booking.ClassSession;
        if (session == null)
        {
            throw new ValidationException("Không tìm thấy thông tin buổi học của lượt đặt chỗ này.");
        }

        if (session.StartAt <= DateTime.UtcNow)
        {
            throw new ValidationException("Không thể hủy buổi học đã diễn ra hoặc đã bắt đầu.");
        }

        // Đọc cấu hình CANCEL_DEADLINE_HOURS (hoặc CANCEL_BOOKING_MIN_HOURS)
        int cancelDeadlineHours = await GetCancelDeadlineHoursAsync(cancellationToken);
        var hoursUntilStart = (session.StartAt - DateTime.UtcNow).TotalHours;

        bool isRefunded = false;
        // Logic: khi có người hủy (sớm hay muộn): chỉ hoàn lượt nếu trước CANCEL_DEADLINE_HOURS
        if (hoursUntilStart >= cancelDeadlineHours)
        {
            if (booking.Membership != null)
            {
                booking.Membership.RemainingSessions += 1;
            }
            isRefunded = true;
        }

        // Đánh dấu hủy booking
        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAt = DateTime.UtcNow;

        // Logic: "nhưng luôn đôn người đầu hàng chờ (PROMOTED, kiểm tra lại gói và giới hạn) và thông báo cho hai bên"
        var waitingEntries = await _waitlistRepository.GetWaitingEntriesBySessionAsync(session.Id, cancellationToken);

        bool promoted = false;
        string? promotedMemberName = null;

        foreach (var candidate in waitingEntries)
        {
            // Kiểm tra lại gói tập và giới hạn của người trong hàng chờ tại thời điểm được đôn
            var candidateEligibleMembership = await TryFindEligibleMembershipAsync(candidate.MemberId, session, cancellationToken);

            if (candidateEligibleMembership != null)
            {
                // Thỏa mãn điều kiện -> ĐÔN LÊN CHÍNH THỨC (PROMOTED)
                candidate.Status = "PROMOTED";

                var promotedBooking = new Booking
                {
                    MemberId = candidate.MemberId,
                    MembershipId = candidateEligibleMembership.Id,
                    Type = BookingType.Class,
                    ClassSessionId = session.Id,
                    Status = BookingStatus.Confirmed,
                    CreatedAt = DateTime.UtcNow
                };

                // Trừ lượt tập của người được đôn
                candidateEligibleMembership.RemainingSessions -= 1;

                await _bookingRepository.AddAsync(promotedBooking, cancellationToken);

                promoted = true;
                promotedMemberName = candidate.Member?.User?.FullName ?? "Hội viên";

                // Thông báo cho người được đôn
                var promotedUserId = candidate.Member?.UserId ?? await _context.Members.Where(m => m.Id == candidate.MemberId).Select(m => m.UserId).FirstOrDefaultAsync(cancellationToken);
                if (promotedUserId != Guid.Empty)
                {
                    await _notificationService.SendNotificationAsync(
                        promotedUserId,
                        "Bạn đã được vào lớp học!",
                        $"Có học viên vừa hủy chỗ, bạn đã được đôn từ danh sách chờ lên danh sách chính thức lớp '{session.GymClass.Name}' vào lúc {session.StartAt:dd/MM/yyyy HH:mm} tại phòng {session.GymClass.Room}.",
                        "SUCCESS",
                        "Booking",
                        promotedBooking.Id,
                        cancellationToken);
                }

                break; // Chỉ đôn 1 người cho 1 slot trống
            }
            else
            {
                // Người này không còn đủ điều kiện gói tập -> đánh dấu không hợp lệ và tiếp tục kiểm tra người kế tiếp
                candidate.Status = "EXPIRED";
                var candidateUserId = candidate.Member?.UserId ?? await _context.Members.Where(m => m.Id == candidate.MemberId).Select(m => m.UserId).FirstOrDefaultAsync(cancellationToken);
                if (candidateUserId != Guid.Empty)
                {
                    await _notificationService.SendNotificationAsync(
                        candidateUserId,
                        "Thông báo danh sách chờ",
                        $"Đã đến lượt bạn vào lớp '{session.GymClass.Name}' lúc {session.StartAt:dd/MM/yyyy HH:mm}, nhưng gói tập hiện tại không đủ điều kiện (hết hạn, bảo lưu hoặc hết lượt).",
                        "WARNING",
                        "WaitlistEntry",
                        candidate.Id,
                        cancellationToken);
                }
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Thông báo cho người hủy chỗ
        var refundMessage = isRefunded
            ? "Lượt tập đã được hoàn lại vào gói tập của bạn."
            : $"Bạn đã hủy trong vòng {cancelDeadlineHours} giờ trước giờ học nên không được hoàn lại lượt tập theo quy định.";

        var cancellingUserId = booking.Member?.UserId ?? await _context.Members.Where(m => m.Id == booking.MemberId).Select(m => m.UserId).FirstOrDefaultAsync(cancellationToken);
        if (cancellingUserId != Guid.Empty)
        {
            await _notificationService.SendNotificationAsync(
                cancellingUserId,
                "Hủy đặt chỗ thành công",
                $"Bạn đã hủy đặt chỗ lớp '{session.GymClass.Name}' ngày {session.StartAt:dd/MM/yyyy HH:mm}. {refundMessage}",
                "INFO",
                "Booking",
                booking.Id,
                cancellationToken);
        }

        return new CancelBookingResultDto
        {
            BookingId = bookingId,
            IsRefunded = isRefunded,
            Message = $"Hủy đặt chỗ thành công. {refundMessage}",
            PromotedWaitlist = promoted,
            PromotedMemberName = promotedMemberName
        };
    }

    public async Task<IReadOnlyList<MyScheduleItemDto>> GetMySchedulesAsync(Guid currentUserId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var member = await _context.Members
            .FirstOrDefaultAsync(m => m.UserId == currentUserId, cancellationToken);

        if (member == null)
        {
            return Array.Empty<MyScheduleItemDto>();
        }

        int cancelDeadlineHours = await GetCancelDeadlineHoursAsync(cancellationToken);

        // 1. Lấy tất cả Bookings (cả Class và PT)
        var bookings = await _bookingRepository.GetByMemberIdWithDetailsAsync(member.Id, fromDate, toDate, cancellationToken);

        // 2. Lấy danh sách Waitlist của hội viên
        var waitlistEntries = await _waitlistRepository.GetByMemberIdWithDetailsAsync(member.Id, cancellationToken);

        var result = new List<MyScheduleItemDto>();

        foreach (var b in bookings)
        {
            if (b.Type == BookingType.Class && b.ClassSession != null)
            {
                var session = b.ClassSession;
                bool canCancel = b.Status == BookingStatus.Confirmed && session.StartAt > DateTime.UtcNow;
                bool isRefundable = canCancel && (session.StartAt - DateTime.UtcNow).TotalHours >= cancelDeadlineHours;

                result.Add(new MyScheduleItemDto
                {
                    Id = b.Id,
                    BookingId = b.Id,
                    Type = "Class",
                    Title = session.GymClass?.Name ?? "Lớp học nhóm",
                    StartAt = session.StartAt,
                    EndAt = session.EndAt,
                    BranchName = session.GymClass?.Branch?.Name ?? string.Empty,
                    Room = session.GymClass?.Room ?? string.Empty,
                    TrainerName = session.Trainer?.User?.FullName ?? string.Empty,
                    Status = b.Status.ToString(),
                    CanCancel = canCancel,
                    IsRefundable = isRefundable
                });
            }
            else if (b.Type == BookingType.PersonalTrainer && b.Availability != null)
            {
                var avail = b.Availability;
                bool canCancel = b.Status == BookingStatus.Confirmed && avail.StartAt > DateTime.UtcNow;

                result.Add(new MyScheduleItemDto
                {
                    Id = b.Id,
                    BookingId = b.Id,
                    Type = "PersonalTrainer",
                    Title = $"Tập PT với HLV {avail.Trainer?.User?.FullName ?? string.Empty}",
                    StartAt = avail.StartAt,
                    EndAt = avail.EndAt,
                    BranchName = avail.Trainer?.Branch?.Name ?? string.Empty,
                    Room = "Khu vực tập PT",
                    TrainerName = avail.Trainer?.User?.FullName ?? string.Empty,
                    Status = b.Status.ToString(),
                    CanCancel = canCancel,
                    IsRefundable = canCancel
                });
            }
        }

        // Đưa các buổi đang chờ (Waitlist) vào lịch
        foreach (var w in waitlistEntries.Where(w => w.Status == "WAITING" && w.ClassSession != null && w.ClassSession.StartAt > DateTime.UtcNow))
        {
            var session = w.ClassSession;
            int position = await _waitlistRepository.GetWaitlistPositionAsync(w.ClassSessionId, w.PriorityLevel, w.RegisteredAt, cancellationToken);

            result.Add(new MyScheduleItemDto
            {
                Id = w.Id,
                WaitlistEntryId = w.Id,
                Type = "Waitlist",
                Title = $"[Danh sách chờ #{position}] {session.GymClass?.Name ?? "Lớp học"}",
                StartAt = session.StartAt,
                EndAt = session.EndAt,
                BranchName = session.GymClass?.Branch?.Name ?? string.Empty,
                Room = session.GymClass?.Room ?? string.Empty,
                TrainerName = session.Trainer?.User?.FullName ?? string.Empty,
                Status = "WAITING",
                CanCancel = true,
                IsRefundable = false,
                WaitlistPriority = w.PriorityLevel,
                WaitlistPosition = position
            });
        }

        return result.OrderBy(r => r.StartAt).ToList();
    }

    #region Helper Methods

    private async Task<Member> ResolveMemberAsync(Guid? requestMemberId, Guid currentUserId, CancellationToken cancellationToken)
    {
        if (requestMemberId.HasValue && requestMemberId.Value != Guid.Empty)
        {
            var m = await _context.Members
                .Include(x => x.User)
                .FirstOrDefaultAsync(x => x.Id == requestMemberId.Value, cancellationToken);

            if (m != null) return m;
        }

        var memberByUser = await _context.Members
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.UserId == currentUserId, cancellationToken);

        if (memberByUser == null)
        {
            throw new NotFoundException("Không tìm thấy thông tin hồ sơ hội viên của người dùng hiện tại.");
        }

        return memberByUser;
    }

    private async Task<Membership> FindEligibleMembershipAsync(Guid memberId, ClassSession session, Guid? requestedMembershipId, CancellationToken cancellationToken)
    {
        var sessionDate = session.StartAt.Date;
        var query = _context.Memberships
            .Include(ms => ms.Plan)
                .ThenInclude(p => p.PlanBranches)
            .Include(ms => ms.FreezeRequests)
            .Where(ms => ms.MemberId == memberId);

        if (requestedMembershipId.HasValue)
        {
            query = query.Where(ms => ms.Id == requestedMembershipId.Value);
        }

        var memberships = await query.ToListAsync(cancellationToken);

        if (!memberships.Any())
        {
            throw new ValidationException("Hội viên chưa đăng ký gói tập nào.");
        }

        string lastFailureReason = string.Empty;

        foreach (var ms in memberships)
        {
            // 1. Kiểm tra IsActiveOn theo ngày của buổi
            if (ms.Status != MembershipStatus.Active)
            {
                lastFailureReason = "Gói tập hiện không ở trạng thái hoạt động (ACTIVE).";
                continue;
            }

            if (ms.StartDate.Date > sessionDate || sessionDate > ms.EndDate.Date)
            {
                lastFailureReason = $"Gói tập không có hiệu lực vào ngày diễn ra buổi học ({sessionDate:dd/MM/yyyy}). Thời hạn gói: {ms.StartDate:dd/MM/yyyy} - {ms.EndDate:dd/MM/yyyy}.";
                continue;
            }

            if (ms.RemainingSessions <= 0)
            {
                lastFailureReason = "Gói tập của bạn đã hết số lượt tập (RemainingSessions = 0).";
                continue;
            }

            // 2. Freeze theo ngày của buổi
            bool isFrozenOnSessionDate = ms.FreezeRequests.Any(f =>
                f.Status == FreezeRequestStatus.Approved &&
                f.FromDate.Date <= sessionDate && sessionDate <= f.ToDate.Date);

            if (isFrozenOnSessionDate)
            {
                lastFailureReason = $"Gói tập đang trong thời gian bảo lưu (Freeze) vào ngày {sessionDate:dd/MM/yyyy}, không thể đặt chỗ.";
                continue;
            }

            // 3. CanAccessBranchAsync
            bool canAccessBranch = ms.Plan.IsAllBranches
                || (ms.BranchId.HasValue && ms.BranchId.Value == session.GymClass.BranchId)
                || ms.Plan.PlanBranches.Any(pb => pb.BranchId == session.GymClass.BranchId);

            if (!canAccessBranch)
            {
                lastFailureReason = $"Gói tập hiện tại không áp dụng tại chi nhánh '{session.GymClass.Branch?.Name}'.";
                continue;
            }

            // 4. Max_Bookings_Per_Month theo tháng của buổi
            int monthlyLimit = ms.Plan.MaxBookingsPerMonth;
            if (monthlyLimit <= 0)
            {
                monthlyLimit = await GetMaxBookingsPerMonthSettingAsync(cancellationToken);
            }

            if (monthlyLimit > 0)
            {
                int bookedInMonth = await _bookingRepository.CountConfirmedBookingsInMonthAsync(
                    memberId,
                    session.StartAt.Year,
                    session.StartAt.Month,
                    cancellationToken);

                if (bookedInMonth >= monthlyLimit)
                {
                    lastFailureReason = $"Bạn đã đạt giới hạn tối đa {monthlyLimit} lượt đặt chỗ trong tháng {session.StartAt.Month}/{session.StartAt.Year}.";
                    continue;
                }
            }

            // Thỏa mãn toàn bộ điều kiện!
            return ms;
        }

        throw new ValidationException(lastFailureReason.Length > 0 ? lastFailureReason : "Không tìm thấy gói tập hợp lệ cho buổi học này.");
    }

    private async Task<Membership?> TryFindEligibleMembershipAsync(Guid memberId, ClassSession session, CancellationToken cancellationToken)
    {
        try
        {
            return await FindEligibleMembershipAsync(memberId, session, null, cancellationToken);
        }
        catch
        {
            return null;
        }
    }

    private async Task<int> GetCancelDeadlineHoursAsync(CancellationToken cancellationToken)
    {
        var setting = await _context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SettingKey == "CANCEL_DEADLINE_HOURS" || s.SettingKey == "CANCEL_BOOKING_MIN_HOURS", cancellationToken);

        if (setting != null && int.TryParse(setting.SettingValue, out int hours) && hours > 0)
        {
            return hours;
        }

        return 2; // Mặc định 2 giờ
    }

    private async Task<int> GetMaxBookingsPerMonthSettingAsync(CancellationToken cancellationToken)
    {
        var setting = await _context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SettingKey == "MAX_BOOKINGS_PER_MONTH" || s.SettingKey == "MAX_CLASS_BOOKINGS_PER_MONTH", cancellationToken);

        if (setting != null && int.TryParse(setting.SettingValue, out int max) && max > 0)
        {
            return max;
        }

        return 0; // 0 = Không giới hạn mặc định
    }

    private static BookingDto MapToBookingDto(Booking b, Member m, Membership ms, ClassSession cs)
    {
        return new BookingDto
        {
            Id = b.Id,
            MemberId = m.Id,
            MemberName = m.User?.FullName ?? string.Empty,
            MembershipId = ms.Id,
            MembershipPlanName = ms.Plan?.Name ?? string.Empty,
            BookingType = "Class",
            ClassSessionId = cs.Id,
            ClassName = cs.GymClass?.Name,
            BranchId = cs.GymClass?.BranchId,
            BranchName = cs.GymClass?.Branch?.Name,
            Room = cs.GymClass?.Room,
            TrainerName = cs.Trainer?.User?.FullName,
            StartAt = cs.StartAt,
            EndAt = cs.EndAt,
            Status = b.Status.ToString(),
            CreatedAt = b.CreatedAt,
            CancelledAt = b.CancelledAt
        };
    }

    #endregion
}
