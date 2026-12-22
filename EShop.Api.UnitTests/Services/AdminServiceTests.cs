using EShop.Api.Enum;
using EShop.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Moq;

namespace EShop.Api.UnitTests.Services;

public class AdminServiceTests
{
    private static Mock<UserManager<IdentityUser>> CreateUserManagerMock()
    {
        var store = new Mock<IUserStore<IdentityUser>>();
        return new Mock<UserManager<IdentityUser>>(
            store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
    }

    private static Mock<RoleManager<IdentityRole>> CreateRoleManagerMock()
    {
        var store = new Mock<IRoleStore<IdentityRole>>();
        return new Mock<RoleManager<IdentityRole>>(
            store.Object,
            null!,
            null!,
            null!,
            Mock.Of<ILogger<RoleManager<IdentityRole>>>());
    }

    [Fact]
    public async Task GetUsersAsync_MapsRolesAndLockoutState()
    {
        var userManager = CreateUserManagerMock();
        var user = new IdentityUser
        {
            Id = "user-1",
            UserName = "Jonas",
            Email = "jonas@example.com",
            LockoutEnd = DateTimeOffset.UtcNow.AddHours(1)
        };
        userManager.SetupGet(manager => manager.Users).Returns(new[] { user }.AsQueryable());
        userManager.Setup(manager => manager.GetRolesAsync(user))
            .ReturnsAsync(new List<string> { "Moderator" });
        var service = new AdminService(userManager.Object, CreateRoleManagerMock().Object);

        var result = await service.GetUsersAsync();

        var response = Assert.Single(result);
        Assert.Equal("user-1", response.Id);
        Assert.Equal("Jonas", response.UserName);
        Assert.Equal("jonas@example.com", response.Email);
        Assert.Equal(new[] { UserRole.Moderator }, response.Roles);
        Assert.True(response.IsBlocked);
    }

    [Fact]
    public async Task BlockUserAsync_ReturnsFalseForMissingUserAndBlocksRegularUser()
    {
        var userManager = CreateUserManagerMock();
        var user = new IdentityUser { Id = "user-1" };
        userManager.Setup(manager => manager.FindByIdAsync("missing"))
            .ReturnsAsync((IdentityUser?)null);
        userManager.Setup(manager => manager.FindByIdAsync("user-1")).ReturnsAsync(user);
        userManager.Setup(manager => manager.IsInRoleAsync(user, "Admin")).ReturnsAsync(false);
        userManager.Setup(manager => manager.SetLockoutEnabledAsync(user, true))
            .ReturnsAsync(IdentityResult.Success);
        userManager.Setup(manager => manager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue))
            .ReturnsAsync(IdentityResult.Success);
        var service = new AdminService(userManager.Object, CreateRoleManagerMock().Object);

        Assert.False(await service.BlockUserAsync("missing", "admin-1"));
        Assert.True(await service.BlockUserAsync("user-1", "admin-1"));
        userManager.Verify(manager => manager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue), Times.Once);
    }

    [Fact]
    public async Task BlockUserAsync_RejectsSelfAndAdminAccounts()
    {
        var userManager = CreateUserManagerMock();
        var user = new IdentityUser { Id = "user-1" };
        userManager.Setup(manager => manager.FindByIdAsync("user-1")).ReturnsAsync(user);
        userManager.Setup(manager => manager.IsInRoleAsync(user, "Admin")).ReturnsAsync(true);
        var service = new AdminService(userManager.Object, CreateRoleManagerMock().Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.BlockUserAsync("user-1", "user-1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.BlockUserAsync("user-1", "admin-1"));
    }

    [Fact]
    public async Task UnblockUserAsync_ReturnsFalseForMissingUserAndClearsLockout()
    {
        var userManager = CreateUserManagerMock();
        var user = new IdentityUser { Id = "user-1", LockoutEnd = DateTimeOffset.MaxValue };
        userManager.Setup(manager => manager.FindByIdAsync("missing"))
            .ReturnsAsync((IdentityUser?)null);
        userManager.Setup(manager => manager.FindByIdAsync("user-1")).ReturnsAsync(user);
        userManager.Setup(manager => manager.SetLockoutEndDateAsync(user, null))
            .ReturnsAsync(IdentityResult.Success);
        var service = new AdminService(userManager.Object, CreateRoleManagerMock().Object);

        Assert.False(await service.UnblockUserAsync("missing"));
        Assert.True(await service.UnblockUserAsync("user-1"));
        userManager.Verify(manager => manager.SetLockoutEndDateAsync(user, null), Times.Once);
    }

    [Fact]
    public async Task ChangeUserRoleAsync_RejectsSelfAndLastAdminDemotion()
    {
        var userManager = CreateUserManagerMock();
        var roleManager = CreateRoleManagerMock();
        var user = new IdentityUser { Id = "user-1" };
        userManager.Setup(manager => manager.FindByIdAsync("user-1")).ReturnsAsync(user);
        roleManager.Setup(manager => manager.RoleExistsAsync("User")).ReturnsAsync(true);
        userManager.Setup(manager => manager.GetRolesAsync(user))
            .ReturnsAsync(new List<string> { "Admin" });
        userManager.Setup(manager => manager.GetUsersInRoleAsync("Admin"))
            .ReturnsAsync(new List<IdentityUser> { user });
        var service = new AdminService(userManager.Object, roleManager.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ChangeUserRoleAsync("user-1", UserRole.User, "user-1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ChangeUserRoleAsync("user-1", UserRole.User, "admin-2"));
    }

    [Fact]
    public async Task ChangeUserRoleAsync_ChangesRoleWhenTargetIsNotLastAdmin()
    {
        var userManager = CreateUserManagerMock();
        var roleManager = CreateRoleManagerMock();
        var user = new IdentityUser { Id = "user-1" };
        userManager.Setup(manager => manager.FindByIdAsync("user-1")).ReturnsAsync(user);
        roleManager.Setup(manager => manager.RoleExistsAsync("Moderator")).ReturnsAsync(true);
        userManager.Setup(manager => manager.GetRolesAsync(user))
            .ReturnsAsync(new List<string> { "User" });
        userManager.Setup(manager => manager.RemoveFromRolesAsync(user, It.IsAny<IEnumerable<string>>()))
            .ReturnsAsync(IdentityResult.Success);
        userManager.Setup(manager => manager.AddToRoleAsync(user, "Moderator"))
            .ReturnsAsync(IdentityResult.Success);
        var service = new AdminService(userManager.Object, roleManager.Object);

        var changed = await service.ChangeUserRoleAsync("user-1", UserRole.Moderator, "admin-1");

        Assert.True(changed);
        userManager.Verify(manager => manager.RemoveFromRolesAsync(user, It.IsAny<IEnumerable<string>>()), Times.Once);
        userManager.Verify(manager => manager.AddToRoleAsync(user, "Moderator"), Times.Once);
    }
}
