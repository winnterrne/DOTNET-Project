using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class EquipmentRepository : GenericRepository<Equipment>, IEquipmentRepository
{
    public EquipmentRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<Equipment>> GetAllByBranchAsync(
        Guid? branchId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Equipments.AsNoTracking();
        if (branchId.HasValue)
            query = query.Where(e => e.BranchId == branchId.Value);

        return await query.OrderBy(e => e.Name).ToListAsync(cancellationToken);
    }
}
