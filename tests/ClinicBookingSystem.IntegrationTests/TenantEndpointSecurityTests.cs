using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Application.Features.Tenants;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Enums;
using ClinicBookingSystem.Infrastructure.Identity;
using ClinicBookingSystem.Infrastructure.Persistence;
using Hangfire;
using Hangfire.MemoryStorage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ClinicBookingSystem.IntegrationTests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public Guid TestTenantId { get; } = Guid.NewGuid();

    private static readonly Microsoft.EntityFrameworkCore.Storage.InMemoryDatabaseRoot _dbRoot = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((ctx, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RunStartupTasks"] = "false",
                ["ConnectionStrings:DefaultConnection"] = "InMemory_TestDb",
                ["Jwt:Secret"] = "THIS_IS_A_VERY_LONG_TEST_KEY_FOR_JWT_TESTING_1234567890",
                ["Jwt:Issuer"] = "TestIssuer",
                ["Jwt:Audience"] = "TestAudience"
            });
        });

        builder.ConfigureServices(services =>
        {
            // Configure Hangfire in-memory storage for test server
            Hangfire.GlobalConfiguration.Configuration.UseMemoryStorage();

            // Replace DbContext with InMemory database for integration testing
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
            if (descriptor != null)
                services.Remove(descriptor);

            services.AddDbContext<ApplicationDbContext>(options =>
            {
                options.UseInMemoryDatabase("TestClinicDb_Shared", _dbRoot);
            });

            // Replace IEmailService with Mock for tests to avoid real SMTP connections
            var emailDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(IEmailService));
            if (emailDescriptor != null)
                services.Remove(emailDescriptor);

            var emailMock = new Moq.Mock<IEmailService>();
            services.AddSingleton(emailMock.Object);
        });
    }

    public ApplicationDbContext CreateDbContext(Guid? tenantId)
    {
        var tenantProviderMock = new Moq.Mock<ITenantProvider>();
        tenantProviderMock.Setup(t => t.TenantId).Returns(tenantId);

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("TestClinicDb_Shared", _dbRoot)
            .Options;

        return new ApplicationDbContext(options, tenantProviderMock.Object);
    }

    public void EnsureSeeded()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.EnsureCreated();
        if (!db.Tenants.Any(t => t.Id == TestTenantId))
        {
            db.Tenants.Add(new Tenant
            {
                Id = TestTenantId,
                Name = "Test Hospital",
                IsActive = true,
                SubscriptionExpiry = DateTime.UtcNow.AddYears(1)
            });
            db.SaveChanges();
        }
    }

    public string GenerateTestToken(UserRole role)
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
        return tokenService.GenerateAccessToken(Guid.NewGuid(), "test@user.com", role, TestTenantId);
    }
}

public class TenantEndpointSecurityTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public TenantEndpointSecurityTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.EnsureSeeded();
        _client = _factory.CreateClient();
    }

    // ─── 1. Anonymous Access Tests ───────────────────────────────────────────────

    [Fact]
    public async Task GetAllTenants_Anonymous_Returns200OK()
    {
        var response = await _client.GetAsync("/api/Tenants");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CreateTenant_Anonymous_Returns401Unauthorized()
    {
        var command = new CreateTenantCommand("New Clinic", "clinic", null, null, null, null);
        var response = await _client.PostAsJsonAsync("/api/Tenants", command);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UpdateTenant_Anonymous_Returns401Unauthorized()
    {
        var command = new UpdateTenantCommand(_factory.TestTenantId, "Updated Clinic", null, null, null, null, null, true);
        var response = await _client.PutAsJsonAsync($"/api/Tenants/{_factory.TestTenantId}", command);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DeleteTenant_Anonymous_Returns401Unauthorized()
    {
        var response = await _client.DeleteAsync($"/api/Tenants/{_factory.TestTenantId}");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─── 2. Non-SuperAdmin Access Tests (Doctor, Receptionist, Admin, User) ────────

    [Theory]
    [InlineData(UserRole.Doctor)]
    [InlineData(UserRole.Receptionist)]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.User)]
    public async Task CreateTenant_NonSuperAdmin_Returns403Forbidden(UserRole role)
    {
        var token = _factory.GenerateTestToken(role);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/Tenants")
        {
            Content = JsonContent.Create(new CreateTenantCommand("Blocked Clinic", null, null, null, null, null))
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Doctor)]
    [InlineData(UserRole.Receptionist)]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.User)]
    public async Task UpdateTenant_NonSuperAdmin_Returns403Forbidden(UserRole role)
    {
        var token = _factory.GenerateTestToken(role);
        var command = new UpdateTenantCommand(_factory.TestTenantId, "Modified Clinic", null, null, null, null, null, true);
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/Tenants/{_factory.TestTenantId}")
        {
            Content = JsonContent.Create(command)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Doctor)]
    [InlineData(UserRole.Receptionist)]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.User)]
    public async Task DeleteTenant_NonSuperAdmin_Returns403Forbidden(UserRole role)
    {
        var token = _factory.GenerateTestToken(role);
        var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/Tenants/{_factory.TestTenantId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ─── 3. SuperAdmin Access Tests ──────────────────────────────────────────────

    [Fact]
    public async Task CreateTenant_SuperAdmin_Returns200OK()
    {
        var token = _factory.GenerateTestToken(UserRole.SuperAdmin);
        var command = new CreateTenantCommand("Super Clinic", "superclinic", "logo.png", null, "123 Main St", "555-0199");
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/Tenants")
        {
            Content = JsonContent.Create(command)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var createdTenant = await response.Content.ReadFromJsonAsync<TenantDto>();
        Assert.NotNull(createdTenant);
        Assert.Equal("Super Clinic", createdTenant.Name);
    }

    [Fact]
    public async Task UpdateTenant_SuperAdmin_Returns200OK()
    {
        var token = _factory.GenerateTestToken(UserRole.SuperAdmin);
        var command = new UpdateTenantCommand(_factory.TestTenantId, "Updated Hospital Name", "updated", null, null, "456 Oak St", "555-0200", true);
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/Tenants/{_factory.TestTenantId}")
        {
            Content = JsonContent.Create(command)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updatedTenant = await response.Content.ReadFromJsonAsync<TenantDto>();
        Assert.NotNull(updatedTenant);
        Assert.Equal("Updated Hospital Name", updatedTenant.Name);
    }

    [Fact]
    public async Task DeleteTenant_SuperAdmin_Returns204NoContent()
    {
        // First create a tenant to delete
        var token = _factory.GenerateTestToken(UserRole.SuperAdmin);
        var createCommand = new CreateTenantCommand("To Be Deleted", null, null, null, null, null);
        var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/Tenants")
        {
            Content = JsonContent.Create(createCommand)
        };
        createRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var createResponse = await _client.SendAsync(createRequest);
        var tenant = await createResponse.Content.ReadFromJsonAsync<TenantDto>();
        Assert.NotNull(tenant);

        // Delete with SuperAdmin token
        var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, $"/api/Tenants/{tenant.Id}");
        deleteRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var deleteResponse = await _client.SendAsync(deleteRequest);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
    }
}
