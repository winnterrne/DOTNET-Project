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

    public async Task<GymClass?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Classes
            .Include(c => c.Branch)
            .Include(c => c.Trainer)
                .ThenInclude(t => t.User)
            .Include(c => c.Sessions)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<GymClass>> GetAllWithDetailsAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        var query = _context.Classes
            .Include(c => c.Branch)
            .Include(c => c.Trainer)
                .ThenInclude(t => t.User)
            .Include(c => c.Sessions)
            .AsNoTracking();

        if (branchId.HasValue)
        {
            query = query.Where(c => c.BranchId == branchId.Value);
        }

        return await query.ToListAsync(cancellationToken);
    }
}
