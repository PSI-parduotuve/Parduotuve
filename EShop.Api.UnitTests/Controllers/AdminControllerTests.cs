using EShop.Api.Controllers;
using EShop.Api.DTO;
using EShop.Api.Enum;
using EShop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace EShop.Api.UnitTests.Controllers;

public class AdminControllerTests
{
    private readonly Mock<IAdminService> _mockService = new();
    private readonly AdminController _controller;

    public AdminControllerTests()
    {
        _controller = new AdminController(_mockService.Object)
        {
            ControllerContext = TestHelpers.CreateControllerContext("admin-1", "Admin")
        };
    }

    [Fact]
    public async Task GetUsers_ReturnsUserList()
    {
        _mockService.Setup(service => service.GetUsersAsync())
            .ReturnsAsync(new List<AdminUserResponse>
            {
                new() { Id = "user-1", UserName = "Jonas", Roles = [UserRole.User] }
            });

        var result = await _controller.GetUsers();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Single(Assert.IsType<List<AdminUserResponse>>(ok.Value));
    }

    [Fact]
    public async Task BlockUser_ReturnsExpectedResultsAndPassesAdminId()
    {
        _mockService.Setup(service => service.BlockUserAsync("user-1", "admin-1"))
            .ReturnsAsync(true);
        _mockService.Setup(service => service.BlockUserAsync("missing", "admin-1"))
            .ReturnsAsync(false);
        _mockService.Setup(service => service.BlockUserAsync("admin-1", "admin-1"))
            .ThrowsAsync(new InvalidOperationException("Negalima blokuoti savęs."));

        Assert.IsType<NoContentResult>(await _controller.BlockUser("user-1"));
        Assert.IsType<NotFoundObjectResult>(await _controller.BlockUser("missing"));
        Assert.IsType<BadRequestObjectResult>(await _controller.BlockUser("admin-1"));
    }

    [Fact]
    public async Task BlockUser_WithoutUserIdClaim_ReturnsUnauthorized()
    {
        _controller.ControllerContext = TestHelpers.CreateControllerContext(null, "Admin");

        var result = await _controller.BlockUser("user-1");

        Assert.IsType<UnauthorizedResult>(result);
        _mockService.Verify(
            service => service.BlockUserAsync(It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task UnblockUser_ReturnsExpectedResults()
    {
        _mockService.Setup(service => service.UnblockUserAsync("user-1")).ReturnsAsync(true);
        _mockService.Setup(service => service.UnblockUserAsync("missing")).ReturnsAsync(false);

        Assert.IsType<NoContentResult>(await _controller.UnblockUser("user-1"));
        Assert.IsType<NotFoundObjectResult>(await _controller.UnblockUser("missing"));
    }

    [Fact]
    public async Task ChangeUserRole_ReturnsExpectedResultsAndPassesAdminId()
    {
        var request = new ChangeUserRoleRequest { NewRole = UserRole.Moderator };
        _mockService.Setup(service => service.ChangeUserRoleAsync("user-1", UserRole.Moderator, "admin-1"))
            .ReturnsAsync(true);
        _mockService.Setup(service => service.ChangeUserRoleAsync("missing", UserRole.Moderator, "admin-1"))
            .ReturnsAsync(false);
        _mockService.Setup(service => service.ChangeUserRoleAsync("invalid", UserRole.Moderator, "admin-1"))
            .ThrowsAsync(new ArgumentException("Netinkama rolė."));
        _mockService.Setup(service => service.ChangeUserRoleAsync("last-admin", UserRole.Moderator, "admin-1"))
            .ThrowsAsync(new InvalidOperationException("Paskutinis administratorius."));

        Assert.IsType<NoContentResult>(await _controller.ChangeUserRole("user-1", request));
        Assert.IsType<NotFoundObjectResult>(await _controller.ChangeUserRole("missing", request));
        Assert.IsType<BadRequestObjectResult>(await _controller.ChangeUserRole("invalid", request));
        Assert.IsType<BadRequestObjectResult>(await _controller.ChangeUserRole("last-admin", request));
    }

    [Fact]
    public async Task ChangeUserRole_WithoutUserIdClaim_ReturnsUnauthorized()
    {
        _controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await _controller.ChangeUserRole(
            "user-1",
            new ChangeUserRoleRequest { NewRole = UserRole.Moderator });

        Assert.IsType<UnauthorizedResult>(result);
        _mockService.Verify(
            service => service.ChangeUserRoleAsync(
                It.IsAny<string>(),
                It.IsAny<UserRole>(),
                It.IsAny<string>()),
            Times.Never);
    }
}
