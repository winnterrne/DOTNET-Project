using DFGymCenter.Application.DTOs;

namespace DFGymCenter.Application.Services.Interfaces;

public interface IAuthService
{
    /// <summary>Xác thực đăng nhập bằng email/username và cấp phát JWT Token.</summary>
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    /// <summary>Đăng ký tài khoản mới và tự động tạo hồ sơ + thẻ hội viên.</summary>
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    /// <summary>Đổi mật khẩu cho người dùng hiện tại.</summary>
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken = default);
    /// <summary>Lấy thông tin hồ sơ của người dùng đang đăng nhập.</summary>
    Task<UserDto> GetMyProfileAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Cập nhật thông tin hồ sơ cá nhân của hội viên.</summary>
    Task<UserDto> UpdateMyProfileAsync(Guid userId, UpdateMemberProfileRequest request, CancellationToken cancellationToken = default);
    /// <summary>Lấy danh sách tài khoản toàn hệ thống theo vai trò và từ khóa tìm kiếm.</summary>
    Task<IReadOnlyList<UserDto>> GetAllUsersAsync(string? role = null, string? search = null, CancellationToken cancellationToken = default);
    /// <summary>Tạo tài khoản nhân viên Lễ tân hoặc Huấn luyện viên gắn chi nhánh.</summary>
    Task<UserDto> CreateStaffAsync(CreateStaffRequest request, CancellationToken cancellationToken = default);
    /// <summary>Khóa hoặc mở khóa trạng thái tài khoản người dùng.</summary>
    Task<UserDto> UpdateUserStatusAsync(Guid targetUserId, UpdateUserStatusRequest request, Guid? currentUserId = null, CancellationToken cancellationToken = default);
    /// <summary>Cập nhật thông tin, vai trò hoặc chi nhánh của người dùng bởi Admin.</summary>
    Task<UserDto> UpdateUserByAdminAsync(Guid targetUserId, UpdateUserAdminRequest request, CancellationToken cancellationToken = default);
    /// <summary>Đặt lại mật khẩu mới cho tài khoản người dùng bởi Admin.</summary>
    Task<UserDto> ResetUserPasswordAsync(Guid targetUserId, ResetUserPasswordRequest request, CancellationToken cancellationToken = default);
    /// <summary>Tìm kiếm danh sách hội viên theo tên, email, SĐT hoặc mã thẻ.</summary>
    Task<IReadOnlyList<MemberDto>> SearchMembersAsync(string? search = null, CancellationToken cancellationToken = default);
    /// <summary>Xem chi tiết hồ sơ hội viên cùng thẻ và gói tập liên quan.</summary>
    Task<MemberDetailDto> GetMemberDetailAsync(Guid memberOrUserId, CancellationToken cancellationToken = default);
    /// <summary>Tạo tài khoản và hồ sơ hội viên mới tại quầy Lễ tân.</summary>
    Task<MemberDto> CreateMemberByStaffAsync(CreateMemberByStaffRequest request, CancellationToken cancellationToken = default);
    /// <summary>Cập nhật thông tin hội viên tại quầy Lễ tân.</summary>
    Task<MemberDto> UpdateMemberByStaffAsync(Guid memberOrUserId, UpdateMemberByStaffRequest request, CancellationToken cancellationToken = default);
    /// <summary>Lấy thông tin hội viên theo mã MemberId hoặc UserId.</summary>
    Task<MemberDto> GetMemberByIdAsync(Guid idOrUserId, CancellationToken cancellationToken = default);
    /// <summary>Tạo hồ sơ hội viên mới.</summary>
    Task<MemberDto> CreateMemberAsync(CreateMemberRequest request, CancellationToken cancellationToken = default);
    /// <summary>Cập nhật thông tin hồ sơ hội viên.</summary>
    Task<MemberDto> UpdateMemberAsync(Guid idOrUserId, UpdateMemberRequest request, string callerRole = "ADMIN", CancellationToken cancellationToken = default);
}
