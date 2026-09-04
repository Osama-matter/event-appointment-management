using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClinicBookingSystem.Application.Features.Appointments;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Enums;
using ClinicBookingSystem.Infrastructure.Identity;
using ClinicBookingSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ClinicBookingSystem.IntegrationTests;

public class AppointmentConcurrencyTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AppointmentConcurrencyTests(CustomWebApplicationFactory factory)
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

    private async Task<(Doctor doctor, DateTime slotDateTime)> SeedDoctorWithScheduleAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var doctorUserId = Guid.NewGuid();
        var docUser = new User
        {
            Id = doctorUserId,
            Email = $"doc_concurrency_{Guid.NewGuid()}@test.com",
            Name = "Dr. Concurrency",
            Role = UserRole.Doctor,
            TenantId = _factory.TestTenantId
        };

        var doctor = new Doctor
        {
            Id = Guid.NewGuid(),
            Name = docUser.Name,
            Specialty = "General",
            UserId = docUser.Id,
            TenantId = _factory.TestTenantId,
            IsActive = true
        };

        // Next Monday at 10:00 AM
        var today = DateTime.UtcNow.Date;
        var daysUntilMonday = ((int)System.DayOfWeek.Monday - (int)today.DayOfWeek + 7) % 7;
        if (daysUntilMonday == 0) daysUntilMonday = 7;
        var nextMonday = today.AddDays(daysUntilMonday);
        var slotDateTime = nextMonday.AddHours(10); // 10:00 AM

        var schedule = new Schedule
        {
            Id = Guid.NewGuid(),
            DoctorId = doctor.Id,
            DayOfWeek = System.DayOfWeek.Monday,
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            SlotDurationMinutes = 30,
            TenantId = _factory.TestTenantId
        };

        db.Users.Add(docUser);
        db.Doctors.Add(doctor);
        db.Schedules.Add(schedule);
        await db.SaveChangesAsync();

        return (doctor, slotDateTime);
    }

    // ─── 1. Concurrent Authenticated Booking: Exactly One 201, One 409, Zero 500s ──

    [Fact]
    public async Task TwoConcurrentAuthenticatedBookings_ExactlyOneSucceeds_OtherGets409_No500_NoDuplicateRows()
    {
        var (doctor, slotDateTime) = await SeedDoctorWithScheduleAsync();

        Guid user1Id = Guid.NewGuid();
        Guid user2Id = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Users.AddRange(
                new User { Id = user1Id, Email = "user1@test.com", Name = "User 1", Role = UserRole.User, TenantId = _factory.TestTenantId },
                new User { Id = user2Id, Email = "user2@test.com", Name = "User 2", Role = UserRole.User, TenantId = _factory.TestTenantId }
            );
            await db.SaveChangesAsync();
        }

        var client1 = _factory.CreateClient();
        client1.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateToken(user1Id, UserRole.User));

        var client2 = _factory.CreateClient();
        client2.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateToken(user2Id, UserRole.User));

        var command = new BookAppointmentCommand(doctor.Id, slotDateTime, "Routine checkup");

        // Fire both requests concurrently
        var task1 = client1.PostAsJsonAsync("/api/Appointments/book", command);
        var task2 = client2.PostAsJsonAsync("/api/Appointments/book", command);

        var responses = await Task.WhenAll(task1, task2);

        var content1 = await responses[0].Content.ReadAsStringAsync();
        var content2 = await responses[1].Content.ReadAsStringAsync();

        var statusCodes = responses.Select(r => r.StatusCode).ToList();

        // Exactly one Created (201) and one Conflict (409)
        Assert.True(statusCodes.Contains(HttpStatusCode.Created), $"Expected 201 Created but got [{statusCodes[0]}, {statusCodes[1]}]. Body 1: {content1}. Body 2: {content2}");
        Assert.Contains(HttpStatusCode.Conflict, statusCodes);
        Assert.DoesNotContain(HttpStatusCode.InternalServerError, statusCodes);

        // Verify in DB that exactly one appointment row exists for this slot
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var saved = await db.Appointments.IgnoreQueryFilters()
                .Where(a => a.DoctorId == doctor.Id && a.SlotDateTime == slotDateTime && a.Status != AppointmentStatus.Cancelled)
                .ToListAsync();

            Assert.Single(saved);
        }
    }

    // ─── 2. Concurrent Public (Guest) Booking: Exactly One 201, One 409, Zero 500s ──

    [Fact]
    public async Task TwoConcurrentPublicBookings_ExactlyOneSucceeds_OtherGets409_No500_NoDuplicateRows()
    {
        var (doctor, slotDateTime) = await SeedDoctorWithScheduleAsync();

        var client1 = _factory.CreateClient();
        client1.DefaultRequestHeaders.Add("X-Tenant-Id", _factory.TestTenantId.ToString());
        var client2 = _factory.CreateClient();
        client2.DefaultRequestHeaders.Add("X-Tenant-Id", _factory.TestTenantId.ToString());

        var cmd1 = new PublicBookAppointmentCommand("Guest A", "01000000001", "guestA@test.com", doctor.Id, slotDateTime, "Guest 1");
        var cmd2 = new PublicBookAppointmentCommand("Guest B", "01000000002", "guestB@test.com", doctor.Id, slotDateTime, "Guest 2");

        var task1 = client1.PostAsJsonAsync("/api/Appointments/public", cmd1);
        var task2 = client2.PostAsJsonAsync("/api/Appointments/public", cmd2);

        var responses = await Task.WhenAll(task1, task2);
        var content1 = await responses[0].Content.ReadAsStringAsync();
        var content2 = await responses[1].Content.ReadAsStringAsync();

        var statusCodes = responses.Select(r => r.StatusCode).ToList();

        Assert.True(statusCodes.Contains(HttpStatusCode.Created), $"Expected 201 Created but got [{statusCodes[0]}, {statusCodes[1]}]. Body 1: {content1}. Body 2: {content2}");
        Assert.Contains(HttpStatusCode.Conflict, statusCodes);
        Assert.DoesNotContain(HttpStatusCode.InternalServerError, statusCodes);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var saved = await db.Appointments.IgnoreQueryFilters()
                .Where(a => a.DoctorId == doctor.Id && a.SlotDateTime == slotDateTime && a.Status != AppointmentStatus.Cancelled)
                .ToListAsync();

            Assert.Single(saved);
        }
    }
}
