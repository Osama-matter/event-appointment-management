using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClinicBookingSystem.Application.Features.Appointments;
using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Enums;
using ClinicBookingSystem.Infrastructure.Persistence;
using ClinicBookingSystem.Infrastructure.Services.Background;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace ClinicBookingSystem.IntegrationTests;

public class TenantIsolationSecurityTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;
    public Guid TenantA { get; } = Guid.NewGuid();
    public Guid TenantB { get; } = Guid.NewGuid();

    public TenantIsolationSecurityTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.EnsureSeeded();
        _client = _factory.CreateClient();
        SeedTwoTenantData();
    }

    private void SeedTwoTenantData()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        if (!db.Tenants.Any(t => t.Id == TenantA))
        {
            db.Tenants.Add(new Tenant { Id = TenantA, Name = "Clinic A", IsActive = true, SubscriptionExpiry = DateTime.UtcNow.AddYears(1) });
            db.Tenants.Add(new Tenant { Id = TenantB, Name = "Clinic B", IsActive = true, SubscriptionExpiry = DateTime.UtcNow.AddYears(1) });

            var doctorA = new Doctor { Id = Guid.NewGuid(), Name = "Dr. Alice", Specialty = "Cardiology", TenantId = TenantA, UserId = Guid.NewGuid() };
            var doctorB = new Doctor { Id = Guid.NewGuid(), Name = "Dr. Bob", Specialty = "Dermatology", TenantId = TenantB, UserId = Guid.NewGuid() };
            db.Doctors.AddRange(doctorA, doctorB);

            var userA = new User { Id = Guid.NewGuid(), Name = "Patient John", Email = "john@a.com", PasswordHash = "hash", Role = UserRole.User, TenantId = TenantA, PhoneNumber = "555-0101" };
            var userB = new User { Id = Guid.NewGuid(), Name = "Patient Jane", Email = "jane@b.com", PasswordHash = "hash", Role = UserRole.User, TenantId = TenantB, PhoneNumber = "555-0202" };
            db.Users.AddRange(userA, userB);

            var apptA = new PatientAppointment
            {
                Id = Guid.NewGuid(),
                DoctorId = doctorA.Id,
                UserId = userA.Id,
                TenantId = TenantA,
                SlotDateTime = DateTime.UtcNow.AddDays(1),
                Status = AppointmentStatus.Confirmed,
                BookingReference = "REF-TENANT-A",
                PatientName = "Patient John",
                PatientPhone = "555-0101"
            };

            var apptB = new PatientAppointment
            {
                Id = Guid.NewGuid(),
                DoctorId = doctorB.Id,
                UserId = userB.Id,
                TenantId = TenantB,
                SlotDateTime = DateTime.UtcNow.AddDays(1),
                Status = AppointmentStatus.Confirmed,
                BookingReference = "REF-TENANT-B",
                PatientName = "Patient Jane",
                PatientPhone = "555-0202"
            };

            db.Appointments.AddRange(apptA, apptB);
            db.SaveChanges();
        }
    }

    // ─── 1. Public Search Hardened Validation Tests ──────────────────────────────

    [Fact]
    public async Task PublicSearch_WithoutTenantContext_Returns400BadRequest()
    {
        var response = await _client.GetAsync("/api/Appointments/public/search?name=John&phone=555-0101");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PublicSearch_WithoutPhone_Returns400BadRequest()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/Appointments/public/search?name=John");
        request.Headers.Add("X-Tenant-Id", TenantA.ToString());

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PublicSearch_WithValidTenantAndPhone_ReturnsOnlyOwnAppointment()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/Appointments/public/search?phone=555-0101");
        request.Headers.Add("X-Tenant-Id", TenantA.ToString());

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var results = await response.Content.ReadFromJsonAsync<List<PublicAppointmentSearchDto>>();
        Assert.NotNull(results);
        Assert.Single(results);
        Assert.Equal("REF-TENANT-A", results[0].BookingReference);
        Assert.Equal("555-0101", results[0].PatientPhone);
    }

    // ─── 2. DbContext Query Filter Strict Isolation Tests ────────────────────────

    [Fact]
    public async Task DbContext_NullTenantContext_ReturnsZeroRowsForTenantEntities()
    {
        using var db = _factory.CreateDbContext(null);

        // When CurrentTenantId is null, queries on ITenantEntity must return 0 rows
        var appointments = await db.Appointments.ToListAsync();
        var doctors = await db.Doctors.ToListAsync();
        var patients = await db.Patients.ToListAsync();

        Assert.Empty(appointments);
        Assert.Empty(doctors);
        Assert.Empty(patients);
    }

    // ─── 3. Positive Regression & Cross-Tenant Isolation Tests ───────────────────

    [Fact]
    public async Task DbContext_TenantAContext_ReturnsOnlyTenantARows_PositiveRegression()
    {
        using var db = _factory.CreateDbContext(TenantA);

        var appointments = await db.Appointments.ToListAsync();
        Assert.NotEmpty(appointments);
        Assert.All(appointments, a => Assert.Equal(TenantA, a.TenantId));
        Assert.DoesNotContain(appointments, a => a.TenantId == TenantB);
    }

    [Fact]
    public async Task DbContext_TenantBContext_ReturnsOnlyTenantBRows_PositiveRegression()
    {
        using var db = _factory.CreateDbContext(TenantB);

        var appointments = await db.Appointments.ToListAsync();
        Assert.NotEmpty(appointments);
        Assert.All(appointments, a => Assert.Equal(TenantB, a.TenantId));
        Assert.DoesNotContain(appointments, a => a.TenantId == TenantA);
    }

    // ─── 4. Background Job Cross-Tenant Access with IgnoreQueryFilters ───────────

    [Fact]
    public async Task BackgroundJob_WithIgnoreQueryFilters_ProcessesAcrossAllTenants()
    {
        using var db = _factory.CreateDbContext(null); // Background job has no HTTP tenant context

        // Background job explicitly using IgnoreQueryFilters
        var allAppointments = await db.Appointments
            .IgnoreQueryFilters()
            .Where(a => !a.IsDeleted)
            .ToListAsync();

        Assert.Contains(allAppointments, a => a.TenantId == TenantA);
        Assert.Contains(allAppointments, a => a.TenantId == TenantB);
    }
}
