using EShop.Api.Enum;

namespace EShop.Api.DTO;

public class ChangeUserRoleRequest
{
    public UserRole NewRole { get; set; }
}