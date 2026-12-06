using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class TrainerAvailabilityRepository : GenericRepository<TrainerAvailability>, ITrainerAvailabilityRepository
{
    public TrainerAvailabilityRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<TrainerAvailability>> GetByTrainerIdAsync(Guid trainerId, CancellationToken cancellationToken = default)
    {
        return await _context.TrainerAvailabilities
            .Where(a => a.TrainerId == trainerId && !a.IsDeleted)
            .OrderBy(a => a.StartAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<TrainerAvailability>> GetByTrainerAndDateRangeAsync(
        Guid trainerId,
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken = default)
    {
        return await _context.TrainerAvailabilities
            .Where(a => a.TrainerId == trainerId && !a.IsDeleted && a.StartAt >= start && a.EndAt <= end)
            .OrderBy(a => a.StartAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> HasConflictAsync(
        Guid trainerId,
        DateTime start,
        DateTime end,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        return await _context.TrainerAvailabilities
            .AnyAsync(a => a.TrainerId == trainerId
                        && !a.IsDeleted
                        && (!excludeId.HasValue || a.Id != excludeId.Value)
                        && a.StartAt < end
                        && a.EndAt > start,
                      cancellationToken);
    }

    public async Task<IReadOnlyList<TrainerAvailability>> GetFilteredByTrainerAsync(
        Guid trainerId,
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.TrainerAvailabilities
            .Where(a => a.TrainerId == trainerId && !a.IsDeleted)
            .AsNoTracking();

        if (from.HasValue)
            query = query.Where(a => a.StartAt >= from.Value);

        if (to.HasValue)
            query = query.Where(a => a.EndAt <= to.Value);

        return await query
            .OrderBy(a => a.StartAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<TrainerAvailability?> GetByIdWithTrainerDetailsAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _context.TrainerAvailabilities
            .Include(a => a.Trainer).ThenInclude(t => t.User)
            .Include(a => a.Trainer).ThenInclude(t => t.Branch)
            .FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted, cancellationToken);
    }

    public async Task<TrainerAvailability?> GetByIdAndTrainerIdAsync(
        Guid id,
        Guid trainerId,
        CancellationToken cancellationToken = default)
    {
        return await _context.TrainerAvailabilities
            .FirstOrDefaultAsync(a => a.Id == id && a.TrainerId == trainerId && !a.IsDeleted, cancellationToken);
    }
}
