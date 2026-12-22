using System.Net;
using EShop.Api.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EShop.Api.IntegrationTests.Authorization;

public class PrivilegedApiTests(WebApplicationFactory<Program> factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task AdminAndModerationEndpoints_RequireTheirConfiguredRoles()
    {
        var adminDenied = await AuthClient.GetAsync("/api/admin/users");
        var reportsDenied = await AuthClient.GetAsync("/api/reports");
        Assert.Equal(HttpStatusCode.Forbidden, adminDenied.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, reportsDenied.StatusCode);

        using var moderatorRequest = new HttpRequestMessage(HttpMethod.Get, "/api/reports");
        moderatorRequest.Headers.Add(TestAuthHandler.RolesHeader, "Moderator");
        var moderatorReports = await AuthClient.SendAsync(moderatorRequest);
        Assert.Equal(HttpStatusCode.OK, moderatorReports.StatusCode);

        using var moderatorAdminRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin/users");
        moderatorAdminRequest.Headers.Add(TestAuthHandler.RolesHeader, "Moderator");
        var moderatorAdminUsers = await AuthClient.SendAsync(moderatorAdminRequest);
        Assert.Equal(HttpStatusCode.Forbidden, moderatorAdminUsers.StatusCode);

        using var adminRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin/users");
        adminRequest.Headers.Add(TestAuthHandler.RolesHeader, "Admin");
        var adminUsers = await AuthClient.SendAsync(adminRequest);
        Assert.Equal(HttpStatusCode.OK, adminUsers.StatusCode);

        using var adminReportsRequest = new HttpRequestMessage(HttpMethod.Get, "/api/reports");
        adminReportsRequest.Headers.Add(TestAuthHandler.RolesHeader, "Admin");
        var adminReports = await AuthClient.SendAsync(adminReportsRequest);
        Assert.Equal(HttpStatusCode.OK, adminReports.StatusCode);
    }
}
