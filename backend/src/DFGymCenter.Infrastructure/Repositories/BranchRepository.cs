using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class BranchRepository : GenericRepository<Branch>, IBranchRepository
{
    public BranchRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Branches.AnyAsync(b => b.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetExistingIdsAsync(
        IEnumerable<Guid> branchIds,
        CancellationToken cancellationToken = default)
    {
        var idList = branchIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (idList.Count == 0)
            return Array.Empty<Guid>();

        return await _context.Branches
            .AsNoTracking()
            .Where(b => idList.Contains(b.Id))
            .Select(b => b.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<Branch?> GetFirstOrderedByNameAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Branches
            .AsNoTracking()
            .OrderBy(b => b.Name)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
