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

public class AppointmentPaymentAndStatusSecurityTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AppointmentPaymentAndStatusSecurityTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.EnsureSeeded();
        _client = _factory.CreateClient();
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

    private async Task<(PatientAppointment appointment, Doctor doctor, User patientUser)> SeedAppointmentAsync(
        Guid? patientUserId = null,
        Guid? doctorUserId = null,
        AppointmentStatus status = AppointmentStatus.Pending,
        bool isPaid = false)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var docUser = new User
        {
            Id = doctorUserId ?? Guid.NewGuid(),
            Email = $"doc_{Guid.NewGuid()}@test.com",
            Name = "Dr. Assigned",
            Role = UserRole.Doctor,
            TenantId = _factory.TestTenantId
        };

        var doctor = new Doctor
        {
            Id = Guid.NewGuid(),
            Name = docUser.Name,
            Specialty = "Cardiology",
            UserId = docUser.Id,
            TenantId = _factory.TestTenantId
        };

        var patUser = new User
        {
            Id = patientUserId ?? Guid.NewGuid(),
            Email = $"pat_{Guid.NewGuid()}@test.com",
            Name = "John Patient",
            Role = UserRole.User, // User role represents patient in backend
            TenantId = _factory.TestTenantId
        };

        var appointment = new PatientAppointment
        {
            Id = Guid.NewGuid(),
            DoctorId = doctor.Id,
            UserId = patUser.Id,
            SlotDateTime = DateTime.UtcNow.AddDays(1),
            Status = status,
            BookingReference = Guid.NewGuid().ToString("N")[..12].ToUpper(),
            IsPaid = isPaid,
            TenantId = _factory.TestTenantId,
            PatientName = patUser.Name,
            PatientPhone = "01011112222"
        };

        db.Users.AddRange(docUser, patUser);
        db.Doctors.Add(doctor);
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();

        return (appointment, doctor, patUser);
    }

    // ─── 1. Patient Attempting To Set IsPaid = true ──────────────────────────────

    [Fact]
    public async Task Patient_AttemptingToSetIsPaidTrue_Returns403Forbidden()
    {
        var (appointment, _, patientUser) = await SeedAppointmentAsync(isPaid: false);

        var token = GenerateToken(patientUser.Id, UserRole.User);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new UpdateAppointmentStatusCommand(appointment.Id, null, IsPaid: true);
        var response = await _client.PutAsJsonAsync($"/api/Appointments/{appointment.Id}/status", payload);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        // Verify in DB that IsPaid was NOT changed
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var updated = await db.Appointments.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == appointment.Id);
        Assert.NotNull(updated);
        Assert.False(updated.IsPaid);
    }

    // ─── 2. Patient Sending Existing IsPaid Value While Cancelling Succeeds ──────

    [Fact]
    public async Task Patient_SendingExistingIsPaidFalse_WhileCancelling_Succeeds()
    {
        var (appointment, _, patientUser) = await SeedAppointmentAsync(status: AppointmentStatus.Pending, isPaid: false);

        var token = GenerateToken(patientUser.Id, UserRole.User);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Frontend sends DTO with current isPaid: false while requesting cancellation
        var payload = new UpdateAppointmentStatusCommand(appointment.Id, AppointmentStatus.Cancelled, IsPaid: false);
        var response = await _client.PutAsJsonAsync($"/api/Appointments/{appointment.Id}/status", payload);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // Verify in DB that appointment is Cancelled and IsPaid remained false
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var updated = await db.Appointments.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == appointment.Id);
        Assert.NotNull(updated);
        Assert.Equal(AppointmentStatus.Cancelled, updated.Status);
        Assert.False(updated.IsPaid);
    }

    // ─── 3. Patient Attempting Unauthorized Status Transitions ───────────────────

    [Theory]
    [InlineData(AppointmentStatus.Confirmed)]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.Rescheduled)]
    public async Task Patient_AttemptingUnauthorizedStatusTransitions_Returns403Forbidden(AppointmentStatus unauthorizedStatus)
    {
        var (appointment, _, patientUser) = await SeedAppointmentAsync(status: AppointmentStatus.Pending, isPaid: false);

        var token = GenerateToken(patientUser.Id, UserRole.User);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new UpdateAppointmentStatusCommand(appointment.Id, unauthorizedStatus, null);
        var response = await _client.PutAsJsonAsync($"/api/Appointments/{appointment.Id}/status", payload);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ─── 4. Patient Attempting To Modify Another Patient's Appointment ────────────

    [Fact]
    public async Task PatientA_AttemptingToCancelPatientBAppointment_Returns403Forbidden()
    {
        var (appointmentB, _, _) = await SeedAppointmentAsync(status: AppointmentStatus.Pending);
        Guid patientAUserId = Guid.NewGuid();

        var tokenA = GenerateToken(patientAUserId, UserRole.User);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);

        var payload = new UpdateAppointmentStatusCommand(appointmentB.Id, AppointmentStatus.Cancelled, null);
        var response = await _client.PutAsJsonAsync($"/api/Appointments/{appointmentB.Id}/status", payload);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ─── 5. Doctor A Attempting To Modify Doctor B's Appointment in Same Clinic ───

    [Fact]
    public async Task DoctorA_AttemptingToModifyDoctorBAppointmentInSameClinic_Returns403Forbidden()
    {
        var (appointmentDocB, _, _) = await SeedAppointmentAsync(status: AppointmentStatus.Pending);

        // Create Doctor A in the same clinic
        Guid doctorAUserId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var docAUser = new User
            {
                Id = doctorAUserId,
                Email = $"docA_{Guid.NewGuid()}@test.com",
                Name = "Dr. Other",
                Role = UserRole.Doctor,
                TenantId = _factory.TestTenantId
            };
            var doctorA = new Doctor
            {
                Id = Guid.NewGuid(),
                Name = docAUser.Name,
                Specialty = "Dermatology",
                UserId = docAUser.Id,
                TenantId = _factory.TestTenantId
            };
            db.Users.Add(docAUser);
            db.Doctors.Add(doctorA);
            await db.SaveChangesAsync();
        }

        var tokenDocA = GenerateToken(doctorAUserId, UserRole.Doctor);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenDocA);

        var payload = new UpdateAppointmentStatusCommand(appointmentDocB.Id, AppointmentStatus.Confirmed, IsPaid: true);
        var response = await _client.PutAsJsonAsync($"/api/Appointments/{appointmentDocB.Id}/status", payload);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ─── 6. Assigned Doctor Modifying Their Own Appointment Succeeds ─────────────

    [Fact]
    public async Task AssignedDoctor_ModifyingOwnAppointment_Succeeds()
    {
        Guid doctorUserId = Guid.NewGuid();
        var (appointment, _, _) = await SeedAppointmentAsync(doctorUserId: doctorUserId, status: AppointmentStatus.Pending);

        var tokenDoctor = GenerateToken(doctorUserId, UserRole.Doctor);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenDoctor);

        var payload = new UpdateAppointmentStatusCommand(appointment.Id, AppointmentStatus.Confirmed, IsPaid: true);
        var response = await _client.PutAsJsonAsync($"/api/Appointments/{appointment.Id}/status", payload);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var updated = await db.Appointments.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == appointment.Id);
        Assert.NotNull(updated);
        Assert.Equal(AppointmentStatus.Confirmed, updated.Status);
        Assert.True(updated.IsPaid);
    }

    // ─── 7. Receptionist / Admin Modifying Status and Setting IsPaid Succeeds ────

    [Theory]
    [InlineData(UserRole.Receptionist)]
    [InlineData(UserRole.Admin)]
    public async Task ClinicStaff_UpdatingStatusAndPayment_Succeeds(UserRole staffRole)
    {
        var (appointment, _, _) = await SeedAppointmentAsync(status: AppointmentStatus.Pending, isPaid: false);
        Guid staffUserId = Guid.NewGuid();

        var tokenStaff = GenerateToken(staffUserId, staffRole);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenStaff);

        var payload = new UpdateAppointmentStatusCommand(appointment.Id, AppointmentStatus.Confirmed, IsPaid: true);
        var response = await _client.PutAsJsonAsync($"/api/Appointments/{appointment.Id}/status", payload);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var updated = await db.Appointments.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == appointment.Id);
        Assert.NotNull(updated);
        Assert.Equal(AppointmentStatus.Confirmed, updated.Status);
        Assert.True(updated.IsPaid);
    }

    // ─── 8. Closed Whitelist: Illegal Status Transition (Completed -> Pending) ───

    [Fact]
    public async Task IllegalStatusTransition_CompletedToPending_ReturnsBadRequest()
    {
        var (appointment, _, _) = await SeedAppointmentAsync(status: AppointmentStatus.Completed);
        Guid adminUserId = Guid.NewGuid();

        var tokenAdmin = GenerateToken(adminUserId, UserRole.Admin);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenAdmin);

        var payload = new UpdateAppointmentStatusCommand(appointment.Id, AppointmentStatus.Pending, null);
        var response = await _client.PutAsJsonAsync($"/api/Appointments/{appointment.Id}/status", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
