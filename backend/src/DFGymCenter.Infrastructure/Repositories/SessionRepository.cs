using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class SessionRepository : GenericRepository<ClassSession>, ISessionRepository
{
    public SessionRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<ClassSession?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.ClassSessions
            .Include(cs => cs.GymClass)
                .ThenInclude(c => c.Branch)
            .Include(cs => cs.Trainer)
                .ThenInclude(t => t.User)
            .Include(cs => cs.Bookings)
                .ThenInclude(b => b.Member)
                    .ThenInclude(m => m.User)
            .Include(cs => cs.Bookings)
                .ThenInclude(b => b.Membership)
            .Include(cs => cs.WaitlistEntries)
                .ThenInclude(w => w.Member)
                    .ThenInclude(m => m.User)
            .FirstOrDefaultAsync(cs => cs.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<ClassSession>> GetByClassIdAsync(Guid classId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        return await GetAllSessionsAsync(classId, null, null, fromDate, toDate, cancellationToken);
    }

    public async Task<IReadOnlyList<ClassSession>> GetAllSessionsAsync(Guid? classId = null, Guid? branchId = null, Guid? trainerId = null, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ClassSessions
            .Include(cs => cs.GymClass)
                .ThenInclude(c => c.Branch)
            .Include(cs => cs.Trainer)
                .ThenInclude(t => t.User)
            .Include(cs => cs.Bookings)
            .Include(cs => cs.WaitlistEntries)
            .AsNoTracking();

        if (classId.HasValue)
        {
            query = query.Where(cs => cs.ClassId == classId.Value);
        }

        if (branchId.HasValue)
        {
            query = query.Where(cs => cs.GymClass.BranchId == branchId.Value);
        }

        if (trainerId.HasValue)
        {
            query = query.Where(cs => cs.TrainerId == trainerId.Value);
        }

        if (fromDate.HasValue)
        {
            query = query.Where(cs => cs.SessionDate >= fromDate.Value.Date);
        }

        if (toDate.HasValue)
        {
            query = query.Where(cs => cs.SessionDate <= toDate.Value.Date);
        }

        return await query.OrderBy(cs => cs.StartAt).ToListAsync(cancellationToken);
    }

    public async Task<bool> HasRoomConflictAsync(Guid branchId, string room, DateTime startAt, DateTime endAt, Guid? excludeSessionId = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ClassSessions
            .Include(cs => cs.GymClass)
            .Where(cs => cs.GymClass.BranchId == branchId 
                      && cs.GymClass.Room == room 
                      && cs.Status != "CANCELLED"
                      && cs.StartAt < endAt 
                      && cs.EndAt > startAt);

        if (excludeSessionId.HasValue)
        {
            query = query.Where(cs => cs.Id != excludeSessionId.Value);
        }

        return await query.AnyAsync(cancellationToken);
    }

    public async Task<bool> HasTrainerConflictAsync(Guid trainerId, DateTime startAt, DateTime endAt, Guid? excludeSessionId = null, CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra lịch dạy các buổi lớp khác của HLV
        var classSessionQuery = _context.ClassSessions
            .Where(cs => cs.TrainerId == trainerId
                      && cs.Status != "CANCELLED"
                      && cs.StartAt < endAt
                      && cs.EndAt > startAt);

        if (excludeSessionId.HasValue)
        {
            classSessionQuery = classSessionQuery.Where(cs => cs.Id != excludeSessionId.Value);
        }

        bool hasClassConflict = await classSessionQuery.AnyAsync(cancellationToken);
        if (hasClassConflict)
        {
            return true;
        }

        // 2. Kiểm tra lịch dạy slot PT đã đặt (IsBooked = true)
        bool hasPtConflict = await _context.TrainerAvailabilities
            .AnyAsync(ta => ta.TrainerId == trainerId
                         && ta.IsBooked
                         && ta.StartAt < endAt
                         && ta.EndAt > startAt, cancellationToken);

        return hasPtConflict;
    }

    public async Task<DateTime?> GetLastSessionDateAsync(Guid classId, CancellationToken cancellationToken = default)
    {
        return await _context.ClassSessions
            .Where(cs => cs.ClassId == classId)
            .MaxAsync(cs => (DateTime?)cs.SessionDate, cancellationToken);
    }

    public async Task AddRangeAsync(IEnumerable<ClassSession> sessions, CancellationToken cancellationToken = default)
    {
        await _context.ClassSessions.AddRangeAsync(sessions, cancellationToken);
    }
}

