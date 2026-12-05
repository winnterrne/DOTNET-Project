using DFGymCenter.Domain.Entities;

namespace DFGymCenter.Domain.Interfaces;

public interface ISystemSettingRepository : IGenericRepository<SystemSetting>
{
    Task<List<SystemSetting>> GetAllWithBranchAsync(Guid? branchId = null, CancellationToken ct = default);
    Task<SystemSetting?> GetByKeyAsync(string key, Guid? branchId = null, CancellationToken ct = default);
}
