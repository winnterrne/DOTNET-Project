using System.Data;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Application.Services.Implementations;

public class MembershipService : IMembershipService
{
    private readonly IMembershipRepository _membershipRepo;
    private readonly IMembershipPlanRepository _planRepo;
    private readonly IPaymentRepository _paymentRepo;
    private readonly IMemberRepository _memberRepo;
    private readonly IBranchRepository _branchRepo;
    private readonly INotificationRepository _notificationRepo;
    private readonly IRealtimeNotifier _realtimeNotifier;
    private readonly IAppDbContext _context;
    private readonly IUnitOfWork _unitOfWork;

    public MembershipService(
        IMembershipRepository membershipRepo,
        IMembershipPlanRepository planRepo,
        IPaymentRepository paymentRepo,
        IMemberRepository memberRepo,
        IBranchRepository branchRepo,
        INotificationRepository notificationRepo,
        IRealtimeNotifier realtimeNotifier,
        IAppDbContext context,
        IUnitOfWork unitOfWork)
    {
        _membershipRepo = membershipRepo;
        _planRepo = planRepo;
        _paymentRepo = paymentRepo;
        _memberRepo = memberRepo;
        _branchRepo = branchRepo;
        _notificationRepo = notificationRepo;
        _realtimeNotifier = realtimeNotifier;
        _context = context;
        _unitOfWork = unitOfWork;
    }

    public async Task<bool> IsActiveOnAsync(Guid memberId, DateTime date, CancellationToken ct = default)
    {
        return await _membershipRepo.HasActiveMembershipAsync(memberId, "MEMBERSHIP", date, ct);
    }

    public async Task<bool> CanAccessBranchAsync(Guid memberId, Guid branchId, DateTime? date = null, CancellationToken ct = default)
    {
        var checkDate = date ?? DateTime.UtcNow;
        var activeMemberships = await _membershipRepo.GetActiveMembershipsOnDateAsync(memberId, checkDate, ct);

        return activeMemberships.Any(m =>
            m.Plan.IsAllBranches ||
            m.BranchId == branchId ||
            m.Plan.PlanBranches.Any(pb => pb.BranchId == branchId));
    }

    public async Task<List<MembershipDto>> GetMyMembershipsAsync(Guid memberId, CancellationToken ct = default)
    {
        var list = await _membershipRepo.GetByMemberIdFullDetailsAsync(memberId, ct);
        return list.Select(m => MembershipMappingHelpers.MapMembershipDto(m)).ToList();
    }

    public async Task<IReadOnlyList<MembershipDto>> GetMyMembershipsByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var member = await _memberRepo.GetByUserIdWithUserAsync(userId, asNoTracking: true, cancellationToken);
        if (member == null) return Array.Empty<MembershipDto>();

        var memberships = await _membershipRepo.GetByMemberIdFullDetailsAsync(member.Id, cancellationToken);
        return memberships.Select(m => MembershipMappingHelpers.MapMembershipDto(m, member.User.FullName)).ToList();
    }

    public async Task<MembershipDto> BuyMembershipAsync(Guid memberId, BuyMembershipDto dto, CancellationToken ct = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async innerCt =>
        {
            var now = DateTime.UtcNow;
            var plan = await _planRepo.GetByIdWithBranchesAsync(dto.PlanId, innerCt)
                ?? throw new NotFoundException($"Không tìm thấy gói tập với mã: {dto.PlanId}");

            if (!plan.IsActive)
                throw new ValidationException("Gói tập này hiện đã ngừng kinh doanh.");

            await ValidateBranchForPlanAsync(plan, dto.BranchId, innerCt);

            var isPt = SchedulingHelpers.IsPtPlan(plan.PlanType);
            if (!isPt)
            {
                if (await _membershipRepo.HasAnyValidMembershipAsync(memberId, "MEMBERSHIP", now, innerCt))
                    throw new DomainException("Bạn đang có gói MEMBERSHIP hiệu lực. Vui lòng sử dụng chức năng gia hạn.");

                await CancelExistingPendingAsync(memberId, isPt: false, innerCt);
            }
            else
            {
                if (!await _membershipRepo.HasAnyValidMembershipAsync(memberId, "MEMBERSHIP", now, innerCt))
                    throw new DomainException("Bạn cần có gói MEMBERSHIP đang hiệu lực trước khi mua gói PT.");

                await CancelExistingPendingAsync(memberId, isPt: true, innerCt);
            }

            var membership = new Membership
            {
                MemberId = memberId,
                PlanId = plan.Id,
                BranchId = dto.BranchId,
                StartDate = now,
                EndDate = now.AddDays(Math.Max(1, plan.DurationDays)),
                RemainingSessions = Math.Max(0, plan.PtSessions),
                Status = MembershipStatus.Pending
            };

            await _membershipRepo.AddAsync(membership, innerCt);
            await _unitOfWork.SaveChangesAsync(innerCt);

            var created = await _membershipRepo.GetByIdWithDetailsAsync(membership.Id, innerCt);
            return MembershipMappingHelpers.MapMembershipDto(created!);
        }, IsolationLevel.Serializable, ct);
    }

    public async Task<MembershipDto> RenewMembershipAsync(Guid memberId, RenewMembershipDto dto, CancellationToken ct = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async innerCt =>
        {
            var oldMembership = await _membershipRepo.GetByIdWithDetailsAsync(dto.RenewedFromId, innerCt)
                ?? throw new NotFoundException($"Không tìm thấy gói tập cần gia hạn: {dto.RenewedFromId}");

            if (oldMembership.MemberId != memberId)
                throw new DomainException("Bạn không có quyền gia hạn gói tập này.");

            if (oldMembership.Status == MembershipStatus.Pending || oldMembership.Status == MembershipStatus.Cancelled)
                throw new DomainException("Chỉ có thể gia hạn từ gói đã kích hoạt hoặc đã hết hạn.");

            var targetPlanId = dto.PlanId ?? oldMembership.PlanId;
            var plan = await _planRepo.GetByIdWithBranchesAsync(targetPlanId, innerCt)
                ?? throw new NotFoundException($"Không tìm thấy gói tập gia hạn: {targetPlanId}");

            if (!plan.IsActive)
                throw new ValidationException("Gói tập này hiện đã ngừng kinh doanh.");

            await ValidateBranchForPlanAsync(plan, dto.BranchId, innerCt);
            await CancelExistingPendingAsync(memberId, SchedulingHelpers.IsPtPlan(plan.PlanType), innerCt);

            var now = DateTime.UtcNow;
            var newStartDate = oldMembership.EndDate > now ? oldMembership.EndDate : now;

            var renewed = new Membership
            {
                MemberId = memberId,
                PlanId = plan.Id,
                BranchId = dto.BranchId,
                RenewedFromId = oldMembership.Id,
                StartDate = newStartDate,
                EndDate = newStartDate.AddDays(Math.Max(1, plan.DurationDays)),
                RemainingSessions = Math.Max(0, plan.PtSessions),
                Status = MembershipStatus.Pending
            };

            await _membershipRepo.AddAsync(renewed, innerCt);
            await _unitOfWork.SaveChangesAsync(innerCt);

            var created = await _membershipRepo.GetByIdWithDetailsAsync(renewed.Id, innerCt);
            return MembershipMappingHelpers.MapMembershipDto(created!);
        }, IsolationLevel.Serializable, ct);
    }

    public async Task<(MembershipDto Membership, PaymentDto Payment)> PurchaseAsync(
        Guid userId,
        PurchaseMembershipRequest request,
        string callerRole = "MEMBER",
        CancellationToken cancellationToken = default)
    {
        var isPrivileged = callerRole.Equals("ADMIN", StringComparison.OrdinalIgnoreCase)
            || callerRole.Equals("STAFF", StringComparison.OrdinalIgnoreCase)
            || callerRole.Equals("RECEPTIONIST", StringComparison.OrdinalIgnoreCase);

        if (!isPrivileged && request.SimulateSuccess)
            throw new UnauthorizedAccessException("Hội viên không được phép tự giả lập kết quả thanh toán.");

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var member = await _memberRepo.GetByUserIdWithUserAsync(userId, asNoTracking: true, ct)
                ?? throw new NotFoundException("Không tìm thấy hồ sơ hội viên cho tài khoản hiện tại.");

            var plan = await _planRepo.GetByIdWithBranchesAsync(request.PlanId, asNoTracking: true, ct)
                ?? throw new NotFoundException("Không tìm thấy gói tập đã chọn.");

            if (!plan.IsActive)
                throw new ValidationException("Gói tập này hiện đã ngừng kinh doanh.");

            var branch = await ResolvePurchaseBranchAsync(plan, request.BranchId, ct);
            var todayVn = SchedulingHelpers.ToVietnamDate(DateTime.UtcNow);
            var nowUtc = DateTime.UtcNow;
            var isPt = SchedulingHelpers.IsPtPlan(plan.PlanType);

            var latestValidGymMembership = await _membershipRepo.GetLatestValidGymMembershipAsync(
                member.Id,
                todayVn,
                excludeMembershipId: null,
                ct);

            DateTime startDate;
            DateTime endDate;
            Guid? renewedFromId = null;

            if (isPt)
            {
                if (latestValidGymMembership == null)
                    throw new ValidationException("Bạn cần có gói hội viên còn hiệu lực để mua gói PT 1-kèm-1.");

                startDate = todayVn;
                endDate = todayVn.AddDays(Math.Max(1, plan.DurationDays));
            }
            else if (latestValidGymMembership != null)
            {
                renewedFromId = latestValidGymMembership.Id;
                startDate = latestValidGymMembership.EndDate.Date.AddDays(1);
                endDate = startDate.AddDays(Math.Max(1, plan.DurationDays));
            }
            else
            {
                startDate = todayVn;
                endDate = todayVn.AddDays(Math.Max(1, plan.DurationDays));
            }

            var membership = new Membership
            {
                MemberId = member.Id,
                PlanId = plan.Id,
                RenewedFromId = renewedFromId,
                BranchId = branch?.Id,
                StartDate = DateTime.SpecifyKind(startDate, DateTimeKind.Utc),
                EndDate = DateTime.SpecifyKind(endDate, DateTimeKind.Utc),
                RemainingSessions = Math.Max(0, plan.PtSessions),
                Status = request.SimulateSuccess ? MembershipStatus.Active : MembershipStatus.Pending
            };

            var method = NormalizePaymentMethod(request.PaymentMethod);
            var payment = new Payment
            {
                MembershipId = membership.Id,
                Amount = plan.Price,
                Method = method,
                Status = request.SimulateSuccess
                    ? PaymentStatus.Completed
                    : (request.DeferPayment ? PaymentStatus.Pending : PaymentStatus.Failed),
                GatewayTxnCode = $"TXN-{nowUtc:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}",
                CreatedAt = nowUtc,
                PaidAt = request.SimulateSuccess ? nowUtc : null
            };

            // Hủy các gói Pending cũ cùng loại bị bỏ dở trước đó
            var existingMemberships = await _membershipRepo.GetByMemberIdForUpdateAsync(member.Id, ct);
            foreach (var oldPending in existingMemberships.Where(m =>
                m.Status == MembershipStatus.Pending &&
                SchedulingHelpers.IsPtPlan(m.Plan?.PlanType) == isPt))
            {
                oldPending.Status = MembershipStatus.Cancelled;
            }

            await _membershipRepo.AddAsync(membership, ct);
            if (request.SimulateSuccess || !request.DeferPayment)
            {
                await _paymentRepo.AddAsync(payment, ct);
            }

            if (request.SimulateSuccess)
            {
                var actionText = isPt ? "Mua gói PT" : renewedFromId.HasValue ? "Gia hạn gói hội viên" : "Đăng ký gói hội viên";
                var notifTitle = $"{actionText} thành công";
                var notifContent = $"Gói {plan.Name} đã được kích hoạt đến {endDate:dd/MM/yyyy} tại {branch?.Name ?? "toàn hệ thống"}.";
                await _notificationRepo.AddAsync(SchedulingHelpers.BuildNotification(
                    member.UserId,
                    "PAYMENT_SUCCESS",
                    notifTitle,
                    notifContent,
                    "Membership",
                    membership.Id), ct);
            }

            await _unitOfWork.SaveChangesAsync(ct);

            membership.Plan = plan;
            membership.Branch = branch;
            payment.Membership = membership;

            return (
                MembershipMappingHelpers.MapMembershipDto(membership, member.User.FullName),
                MembershipMappingHelpers.MapPaymentDto(payment, member.User.FullName));
        }, IsolationLevel.Serializable, cancellationToken);
    }

    public async Task<(MembershipDto Membership, PaymentDto Payment)> RetryPaymentAsync(
        Guid userId,
        Guid membershipId,
        RetryPaymentRequest request,
        string callerRole = "MEMBER",
        CancellationToken cancellationToken = default)
    {
        var isPrivileged = callerRole.Equals("ADMIN", StringComparison.OrdinalIgnoreCase)
            || callerRole.Equals("STAFF", StringComparison.OrdinalIgnoreCase)
            || callerRole.Equals("RECEPTIONIST", StringComparison.OrdinalIgnoreCase);

        if (!isPrivileged && request.SimulateSuccess)
            throw new UnauthorizedAccessException("Hội viên không được phép tự giả lập kết quả thanh toán.");

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var member = await _memberRepo.GetByUserIdWithUserAsync(userId, asNoTracking: true, ct)
                ?? throw new NotFoundException("Không tìm thấy hồ sơ hội viên.");

            var membership = await _membershipRepo.GetByIdAndMemberIdWithDetailsAsync(membershipId, member.Id, ct)
                ?? throw new NotFoundException("Không tìm thấy gói đăng ký cần thanh toán lại.");

            if (membership.Status != MembershipStatus.Pending)
                throw new ValidationException("Gói đăng ký này đã được thanh toán hoặc không còn ở trạng thái chờ thanh toán.");

            if (await _paymentRepo.HasCompletedPaymentForMembershipAsync(membership.Id, ct))
                throw new ValidationException("Gói đăng ký này đã được thanh toán thành công trước đó.");

            if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty)
            {
                var branch = await ResolvePurchaseBranchAsync(membership.Plan, request.BranchId, ct);
                if (branch != null)
                {
                    membership.BranchId = branch.Id;
                    membership.Branch = branch;
                }
            }

            var todayVn = SchedulingHelpers.ToVietnamDate(DateTime.UtcNow);
            var nowUtc = DateTime.UtcNow;
            var isPt = SchedulingHelpers.IsPtPlan(membership.Plan.PlanType);

            if (request.SimulateSuccess)
            {
                var latestValidGymMembership = await _membershipRepo.GetLatestValidGymMembershipAsync(
                    member.Id,
                    todayVn,
                    excludeMembershipId: membership.Id,
                    ct);

                DateTime startDate;
                DateTime endDate;
                if (!isPt && latestValidGymMembership != null)
                {
                    membership.RenewedFromId = latestValidGymMembership.Id;
                    startDate = latestValidGymMembership.EndDate.Date.AddDays(1);
                    endDate = startDate.AddDays(Math.Max(1, membership.Plan.DurationDays));
                }
                else
                {
                    startDate = todayVn;
                    endDate = todayVn.AddDays(Math.Max(1, membership.Plan.DurationDays));
                }

                membership.StartDate = DateTime.SpecifyKind(startDate, DateTimeKind.Utc);
                membership.EndDate = DateTime.SpecifyKind(endDate, DateTimeKind.Utc);
                membership.Status = MembershipStatus.Active;
            }

            var method = NormalizePaymentMethod(request.PaymentMethod);
            var payment = new Payment
            {
                MembershipId = membership.Id,
                Amount = membership.Plan.Price,
                Method = method,
                Status = request.SimulateSuccess ? PaymentStatus.Completed : PaymentStatus.Failed,
                GatewayTxnCode = $"TXN-{nowUtc:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}",
                CreatedAt = nowUtc,
                PaidAt = request.SimulateSuccess ? nowUtc : null
            };

            await _paymentRepo.AddAsync(payment, ct);

            if (request.SimulateSuccess)
            {
                const string notifTitle = "Thanh toán gói tập thành công";
                var notifContent = $"Gói {membership.Plan.Name} đã được kích hoạt đến {membership.EndDate:dd/MM/yyyy}.";
                await _notificationRepo.AddAsync(SchedulingHelpers.BuildNotification(
                    member.UserId,
                    "PAYMENT_SUCCESS",
                    notifTitle,
                    notifContent,
                    "Membership",
                    membership.Id), ct);
            }

            await _unitOfWork.SaveChangesAsync(ct);

            payment.Membership = membership;
            return (
                MembershipMappingHelpers.MapMembershipDto(membership, member.User.FullName),
                MembershipMappingHelpers.MapPaymentDto(payment, member.User.FullName));
        }, IsolationLevel.Serializable, cancellationToken);
    }

    private async Task ValidateBranchForPlanAsync(MembershipPlan plan, Guid branchId, CancellationToken ct)
    {
        var branchExists = await _context.Branches.AnyAsync(b => b.Id == branchId && b.IsActive, ct);
        if (!branchExists)
            throw new ValidationException("Chi nhánh không tồn tại hoặc đã ngưng hoạt động.");

        if (!plan.IsAllBranches && !plan.PlanBranches.Any(pb => pb.BranchId == branchId))
            throw new ValidationException("Chi nhánh bạn chọn không nằm trong phạm vi áp dụng của gói tập này.");
    }

    private async Task CancelExistingPendingAsync(Guid memberId, bool isPt, CancellationToken ct)
    {
        var pendings = await _membershipRepo.GetByMemberIdForUpdateAsync(memberId, ct);
        foreach (var item in pendings.Where(m =>
            m.Status == MembershipStatus.Pending &&
            SchedulingHelpers.IsPtPlan(m.Plan?.PlanType) == isPt))
        {
            item.Status = MembershipStatus.Cancelled;
        }
    }

    private async Task<Branch?> ResolvePurchaseBranchAsync(
        MembershipPlan plan,
        Guid? requestedBranchId,
        CancellationToken cancellationToken)
    {
        if (requestedBranchId.HasValue && requestedBranchId.Value != Guid.Empty)
        {
            var branch = await _branchRepo.GetByIdAsync(requestedBranchId.Value, cancellationToken)
                ?? throw new NotFoundException("Không tìm thấy chi nhánh đã chọn.");

            if (!plan.IsAllBranches &&
                plan.PlanBranches.Count > 0 &&
                plan.PlanBranches.All(pb => pb.BranchId != branch.Id))
            {
                throw new ValidationException($"Gói '{plan.Name}' không áp dụng cho chi nhánh {branch.Name}.");
            }

            return branch;
        }

        if (!plan.IsAllBranches && plan.PlanBranches.Count > 0)
        {
            var firstAllowedBranchId = plan.PlanBranches.First().BranchId;
            return await _branchRepo.GetByIdAsync(firstAllowedBranchId, cancellationToken);
        }

        return await _branchRepo.GetFirstOrderedByNameAsync(cancellationToken);
    }

    private static string NormalizePaymentMethod(string? method)
    {
        if (string.IsNullOrWhiteSpace(method)) return "ZaloPay";
        return method.Trim().ToLowerInvariant() switch
        {
            "zalopay" => "ZaloPay",
            "vnpay" => "VNPay",
            "momo" => "MoMo",
            "card" => "Card",
            "banking" => "Banking",
            "cash" => "Cash",
            _ => method.Trim()
        };
    }
}
