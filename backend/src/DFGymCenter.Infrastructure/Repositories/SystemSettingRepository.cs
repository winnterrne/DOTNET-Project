using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class SystemSettingRepository : GenericRepository<SystemSetting>, ISystemSettingRepository
{
    public SystemSettingRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<List<SystemSetting>> GetAllWithBranchAsync(Guid? branchId = null, CancellationToken ct = default)
    {
        var query = _context.SystemSettings
            .AsNoTracking()
            .Include(s => s.Branch)
            .AsQueryable();

        if (branchId.HasValue)
            query = query.Where(s => s.BranchId == branchId.Value || s.BranchId == null);

        return await query
            .OrderBy(s => s.BranchId == null ? 0 : 1)
            .ThenBy(s => s.SettingKey)
            .ToListAsync(ct);
    }

    public async Task<SystemSetting?> GetByKeyAsync(string key, Guid? branchId = null, CancellationToken ct = default)
    {
        var normalizedKey = key.Trim().ToUpperInvariant();

        if (branchId.HasValue)
        {
            var branchSetting = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.SettingKey == normalizedKey && s.BranchId == branchId.Value, ct);
            if (branchSetting != null)
                return branchSetting;
        }

        return await _context.SystemSettings
            .FirstOrDefaultAsync(s => s.SettingKey == normalizedKey && s.BranchId == null, ct);
    }
}
