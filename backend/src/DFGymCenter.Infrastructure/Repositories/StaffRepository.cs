using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class StaffRepository : GenericRepository<Staff>, IStaffRepository
{
    public StaffRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<Staff?> GetByUserIdWithBranchAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _context.Staff
            .Include(s => s.User)
            .Include(s => s.Branch)
            .FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);
    }

    public async Task<Staff?> GetByUserIdWithUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _context.Staff
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetStaffUserIdsByBranchIdAsync(
        Guid branchId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Staff
            .AsNoTracking()
            .Where(s => s.BranchId == branchId)
            .Select(s => s.UserId)
            .ToListAsync(cancellationToken);
    }
}
