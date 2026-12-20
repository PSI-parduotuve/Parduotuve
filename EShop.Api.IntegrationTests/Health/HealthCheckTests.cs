using System.Net;
using EShop.Api.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace EShop.Api.IntegrationTests.Health;

public class HealthCheckTests(WebApplicationFactory<Program> factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Readiness_WhenDatabaseIsAvailable_ReturnsOk()
    {
        var response = await Client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Liveness_RemainsHealthyWhenAReadinessCheckFails()
    {
        using var failingReadinessFactory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddHealthChecks().AddCheck(
                    "test-database",
                    () => HealthCheckResult.Unhealthy(),
                    tags: ["ready"])));
        using var client = failingReadinessFactory.CreateClient();

        var livenessResponse = await client.GetAsync("/health/live");
        var readinessResponse = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, livenessResponse.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, readinessResponse.StatusCode);
    }
}
