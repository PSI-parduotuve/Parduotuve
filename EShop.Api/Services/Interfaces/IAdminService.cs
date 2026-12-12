using EShop.Api.DTO;
using EShop.Api.Enum;

namespace EShop.Api.Services.Interfaces;

public interface IAdminService
{
    Task<List<AdminUserResponse>> GetUsersAsync();

    Task<bool> BlockUserAsync(string userId, string currentAdminId);

    Task<bool> UnblockUserAsync(string userId);

    Task<bool> ChangeUserRoleAsync(
        string userId,
        UserRole newRole,
        string currentAdminId);
}