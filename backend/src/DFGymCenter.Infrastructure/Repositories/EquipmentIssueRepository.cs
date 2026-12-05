using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class EquipmentIssueRepository : GenericRepository<EquipmentIssue>, IEquipmentIssueRepository
{
    public EquipmentIssueRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<EquipmentIssue>> GetReportsWithDetailsAsync(
        Guid? equipmentId = null,
        Guid? branchId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.EquipmentIssues
            .AsNoTracking()
            .Include(i => i.Equipment)
            .Include(i => i.Logs)
            .AsQueryable();

        if (equipmentId.HasValue)
            query = query.Where(i => i.EquipmentId == equipmentId.Value);

        if (branchId.HasValue)
            query = query.Where(i => i.Equipment.BranchId == branchId.Value);

        return await query
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<EquipmentIssue?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.EquipmentIssues
            .Include(i => i.Equipment)
            .Include(i => i.Reporter)
            .Include(i => i.Logs)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
    }

    public async Task AddLogAsync(EquipmentIssueLog log, CancellationToken cancellationToken = default)
    {
        await _context.EquipmentIssueLogs.AddAsync(log, cancellationToken);
    }

    public async Task<int> CountOpenByBranchAsync(Guid branchId, CancellationToken cancellationToken = default)
    {
        return await _context.EquipmentIssues
            .AsNoTracking()
            .CountAsync(i =>
                i.Equipment.BranchId == branchId &&
                (i.Status == IssueStatus.Open || i.Status == IssueStatus.Investigating),
                cancellationToken);
    }
}
