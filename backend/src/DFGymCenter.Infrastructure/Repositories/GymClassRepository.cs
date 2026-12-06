using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class GymClassRepository : GenericRepository<GymClass>, IGymClassRepository
{
    public GymClassRepository(AppDbContext context) : base(context)
    {
    }

    private IQueryable<GymClass> QueryWithDetails() => _context.Classes
        .Include(c => c.Branch)
        .Include(c => c.Trainer)
            .ThenInclude(t => t.User)
        .Include(c => c.Sessions)
        .Include(c => c.Reviews);

    public async Task<IReadOnlyList<GymClass>> GetAllWithDetailsAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default)
    {
        return await GetAllWithDetailsAsync(branchId, null, cancellationToken);
    }

    public async Task<IReadOnlyList<GymClass>> GetAllWithDetailsAsync(
        Guid? branchId,
        Guid? trainerId,
        CancellationToken cancellationToken = default)
    {
        var query = QueryWithDetails().AsNoTracking();

        if (branchId.HasValue && branchId.Value != Guid.Empty)
            query = query.Where(c => c.BranchId == branchId.Value);

        if (trainerId.HasValue && trainerId.Value != Guid.Empty)
            query = query.Where(c => c.TrainerId == trainerId.Value || c.Trainer.UserId == trainerId.Value);

        return await query
            .OrderBy(c => c.DayOfWeek)
            .ThenBy(c => c.StartTime)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GymClass>> GetAllWithBranchAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Classes
            .AsNoTracking()
            .Include(c => c.Branch)
            .AsQueryable();

        if (branchId.HasValue)
            query = query.Where(c => c.BranchId == branchId.Value);

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<GymClass?> GetByIdWithDetailsAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await QueryWithDetails()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public async Task<bool> HasRoomConflictAsync(
        Guid branchId,
        string room,
        int dayOfWeek,
        TimeSpan startTime,
        TimeSpan endTime,
        Guid? excludeClassId = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedRoom = room.Trim().ToLower();
        return await _context.Classes
            .AsNoTracking()
            .AnyAsync(c =>
                c.IsActive &&
                c.BranchId == branchId &&
                c.Room.Trim().ToLower() == normalizedRoom &&
                c.DayOfWeek == dayOfWeek &&
                (!excludeClassId.HasValue || c.Id != excludeClassId.Value) &&
                c.StartTime < endTime &&
                startTime < c.EndTime,
                cancellationToken);
    }

    public async Task<bool> HasTrainerClassConflictAsync(
        Guid trainerId,
        int dayOfWeek,
        TimeSpan startTime,
        TimeSpan endTime,
        Guid? excludeClassId = null,
        CancellationToken cancellationToken = default)
    {
        return await _context.Classes
            .AsNoTracking()
            .AnyAsync(c =>
                c.IsActive &&
                c.TrainerId == trainerId &&
                c.DayOfWeek == dayOfWeek &&
                (!excludeClassId.HasValue || c.Id != excludeClassId.Value) &&
                c.StartTime < endTime &&
                startTime < c.EndTime,
                cancellationToken);
    }
}
