using DFGymCenter.Application.DTOs.Branch;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IBranchService
{
    /// <summary>Lấy danh sách tất cả chi nhánh phòng tập.</summary>
    Task<IEnumerable<BranchDto>> GetAllBranchesAsync(CancellationToken cancellationToken = default);
    /// <summary>Lấy chi tiết một chi nhánh theo mã.</summary>
    Task<BranchDto?> GetBranchByIdAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>Tạo mới một chi nhánh phòng tập.</summary>
    Task<BranchDto> CreateBranchAsync(CreateBranchDto dto, CancellationToken cancellationToken = default);
    /// <summary>Cập nhật thông tin chi nhánh phòng tập.</summary>
    Task<BranchDto?> UpdateBranchAsync(Guid id, UpdateBranchDto dto, CancellationToken cancellationToken = default);
    /// <summary>Xóa hoặc ngừng hoạt động chi nhánh nếu đã có dữ liệu liên kết.</summary>
    Task<(bool Deleted, bool Deactivated, string Message)> DeleteBranchAsync(Guid id, CancellationToken cancellationToken = default);
}
