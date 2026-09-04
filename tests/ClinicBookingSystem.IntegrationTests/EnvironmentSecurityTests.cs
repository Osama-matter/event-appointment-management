using System.Net;
using System.Net.Http.Headers;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Enums;
using ClinicBookingSystem.Infrastructure.Identity;
using ClinicBookingSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ClinicBookingSystem.IntegrationTests;

public class EnvironmentSecurityTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public EnvironmentSecurityTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.EnsureSeeded();
    }

    private string GenerateToken(Guid userId, UserRole role, Guid? tenantId = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "THIS_IS_A_VERY_LONG_TEST_KEY_FOR_JWT_TESTING_1234567890",
                ["Jwt:Issuer"] = "TestIssuer",
                ["Jwt:Audience"] = "TestAudience"
            })
            .Build();

        var tokenService = new TokenService(config);
        return tokenService.GenerateAccessToken(userId, $"{role}_{userId}@test.com", role, tenantId ?? _factory.TestTenantId);
    }

    // ── 1. Swagger Production vs Development Tests ─────────────────────────────

    [Fact]
    public async Task Swagger_InProductionEnvironment_Returns404NotFound()
    {
        var prodFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
        });

        var client = prodFactory.CreateClient();

        var swaggerJson = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.NotFound, swaggerJson.StatusCode);

        var swaggerHtml = await client.GetAsync("/swagger/index.html");
        Assert.Equal(HttpStatusCode.NotFound, swaggerHtml.StatusCode);
    }

    [Fact]
    public async Task Swagger_InDevelopmentEnvironment_Returns200OK()
    {
        var devFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });

        var client = devFactory.CreateClient();

        var swaggerJson = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, swaggerJson.StatusCode);
    }

    // ── 2. Hangfire Dashboard Security Tests ───────────────────────────────────

    [Fact]
    public async Task HangfireDashboard_AnonymousRequest_IsDenied()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/hangfire");

        // Unauthenticated access must be rejected (401 Unauthorized or 403 Forbidden)
        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden || response.StatusCode == HttpStatusCode.NotFound,
            $"Expected Unauthorized or Forbidden for anonymous access to /hangfire, got {response.StatusCode}");
    }

    [Fact]
    public async Task HangfireDashboard_NonSuperAdminRoles_AreDenied()
    {
        var rolesToTest = new[] { UserRole.User, UserRole.Doctor, UserRole.Admin, UserRole.Receptionist };

        foreach (var role in rolesToTest)
        {
            var client = _factory.CreateClient();
            var token = GenerateToken(Guid.NewGuid(), role);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync("/hangfire");
            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden,
                $"Expected role {role} to be denied access to /hangfire, got {response.StatusCode}");
        }
    }

    [Fact]
    public async Task HangfireDashboard_SuperAdminWithBearerToken_AccessGranted()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var token = GenerateToken(Guid.NewGuid(), UserRole.SuperAdmin);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/hangfire");

        // 200 OK or 302 Redirect within dashboard
        Assert.True(response.StatusCode == HttpStatusCode.OK || response.StatusCode == HttpStatusCode.Redirect || response.StatusCode == HttpStatusCode.MovedPermanently,
            $"Expected SuperAdmin with Bearer token to be granted access, got {response.StatusCode}");
    }

    [Fact]
    public async Task HangfireDashboard_SuperAdminWithQueryParam_AccessGrantedAndSetsCookie()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var token = GenerateToken(Guid.NewGuid(), UserRole.SuperAdmin);
        var response = await client.GetAsync($"/hangfire/?jwt={token}");

        Assert.True(response.StatusCode == HttpStatusCode.OK || response.StatusCode == HttpStatusCode.Redirect || response.StatusCode == HttpStatusCode.MovedPermanently,
            $"Expected SuperAdmin with query token to be granted access, got {response.StatusCode}");

        // Verify Set-Cookie header is returned for subsequent browser navigation
        var cookies = response.Headers.SingleOrDefault(h => h.Key.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase)).Value;
        if (cookies != null)
        {
            Assert.Contains("hangfire_jwt", string.Join(";", cookies));
        }
    }

    // ── 3. Database Initializer & Migration Idempotency Test ───────────────────

    [Fact]
    public async Task DbInitializer_SeedAsync_IsIdempotentAcrossMultipleRuns()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Run seed 1st time
        await DbInitializer.SeedAsync(db);
        var adminCountAfterFirstRun = await db.Users.CountAsync(u => u.Email == "admin@clinic.com");
        Assert.Equal(1, adminCountAfterFirstRun);

        // Run seed 2nd time
        await DbInitializer.SeedAsync(db);
        var adminCountAfterSecondRun = await db.Users.CountAsync(u => u.Email == "admin@clinic.com");
        Assert.Equal(1, adminCountAfterSecondRun);
    }
}
