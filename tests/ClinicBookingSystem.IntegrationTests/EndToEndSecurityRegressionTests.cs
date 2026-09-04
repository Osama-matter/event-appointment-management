using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClinicBookingSystem.Application.Features.Auth;
using ClinicBookingSystem.Application.Features.Appointments;
using ClinicBookingSystem.Application.Features.Visits;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Enums;
using ClinicBookingSystem.Infrastructure.Identity;
using ClinicBookingSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ClinicBookingSystem.IntegrationTests;

public class EndToEndSecurityRegressionTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public EndToEndSecurityRegressionTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.EnsureSeeded();
        _client = _factory.CreateClient();
    }

    private string GenerateToken(Guid userId, string email, UserRole role, Guid tenantId)
    {
        var tokenService = new TokenService(_factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>());
        return tokenService.GenerateAccessToken(userId, email, role, tenantId);
    }

    // ── Scenario 1: Cross-tenant harvest scenario ─────────────────────────────
    [Fact]
    public async Task Scenario1_CrossTenantHarvest_ReturnsZeroCrossTenantLeakage()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Tenants.Add(new Tenant { Id = tenantA, Name = "Harvest Clinic A", IsActive = true, SubscriptionExpiry = DateTime.UtcNow.AddYears(1) });
            db.Tenants.Add(new Tenant { Id = tenantB, Name = "Harvest Clinic B", IsActive = true, SubscriptionExpiry = DateTime.UtcNow.AddYears(1) });

            var docA = new Doctor { Id = Guid.NewGuid(), Name = "Dr. HarvA", Specialty = "General", TenantId = tenantA, UserId = Guid.NewGuid() };
            var docB = new Doctor { Id = Guid.NewGuid(), Name = "Dr. HarvB", Specialty = "General", TenantId = tenantB, UserId = Guid.NewGuid() };
            db.Doctors.AddRange(docA, docB);

            db.Appointments.Add(new PatientAppointment
            {
                Id = Guid.NewGuid(),
                DoctorId = docA.Id,
                TenantId = tenantA,
                SlotDateTime = DateTime.UtcNow.AddDays(2),
                Status = AppointmentStatus.Confirmed,
                BookingReference = "HARV-A-001",
                PatientName = "Target Patient A",
                PatientPhone = "1234567890"
            });
            db.Appointments.Add(new PatientAppointment
            {
                Id = Guid.NewGuid(),
                DoctorId = docB.Id,
                TenantId = tenantB,
                SlotDateTime = DateTime.UtcNow.AddDays(2),
                Status = AppointmentStatus.Confirmed,
                BookingReference = "HARV-B-001",
                PatientName = "Target Patient B",
                PatientPhone = "1234567890"
            });
            await db.SaveChangesAsync();
        }

        // Search with Tenant A header -> Returns ONLY Tenant A appointment
        var reqA = new HttpRequestMessage(HttpMethod.Get, "/api/Appointments/public/search?phone=1234567890");
        reqA.Headers.Add("X-Tenant-Id", tenantA.ToString());
        var resA = await _client.SendAsync(reqA);
        Assert.Equal(HttpStatusCode.OK, resA.StatusCode);
        var bodyA = await resA.Content.ReadAsStringAsync();
        Assert.Contains("HARV-A-001", bodyA);
        Assert.DoesNotContain("HARV-B-001", bodyA);

        // Search without Tenant header -> Rejected with BadRequest (Tenant required)
        var reqNoTenant = new HttpRequestMessage(HttpMethod.Get, "/api/Appointments/public/search?phone=1234567890");
        var resNoTenant = await _client.SendAsync(reqNoTenant);
        Assert.True(resNoTenant.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Forbidden, "Anonymous search without tenant context must be rejected.");
    }

    // ── Scenario 2: Unauthorized tenant deletion scenario ─────────────────────
    [Fact]
    public async Task Scenario2_UnauthorizedTenantDeletion_Returns401_AndTenantRemainsInDb()
    {
        var targetTenantId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Tenants.Add(new Tenant { Id = targetTenantId, Name = "Protected Tenant", IsActive = true, SubscriptionExpiry = DateTime.UtcNow.AddYears(1) });
            await db.SaveChangesAsync();
        }

        var delReq = new HttpRequestMessage(HttpMethod.Delete, $"/api/Tenants/{targetTenantId}");
        var delRes = await _client.SendAsync(delReq);

        Assert.Equal(HttpStatusCode.Unauthorized, delRes.StatusCode);

        // Verify DB state
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var exists = await db.Tenants.IgnoreQueryFilters().AnyAsync(t => t.Id == targetTenantId && !t.IsDeleted);
            Assert.True(exists, "Tenant record must remain in database after unauthorized deletion attempt.");
        }
    }

    // ── Scenario 3: Chained attack scenario by Patient A ──────────────────────
    [Fact]
    public async Task Scenario3_ChainedAttackScenario_AllMaliciousStepsRejected()
    {
        var tenantId = _factory.TestTenantId;
        var otherTenantId = Guid.NewGuid();
        var patientA_User = new User { Id = Guid.NewGuid(), Name = "Patient A", Email = $"attack_a_{Guid.NewGuid()}@test.com", PasswordHash = "hash", Role = UserRole.User, TenantId = tenantId };
        var patientB_User = new User { Id = Guid.NewGuid(), Name = "Patient B", Email = $"attack_b_{Guid.NewGuid()}@test.com", PasswordHash = "hash", Role = UserRole.User, TenantId = tenantId };
        var doc = new Doctor { Id = Guid.NewGuid(), Name = "Dr. Chained", Specialty = "General", TenantId = tenantId, UserId = Guid.NewGuid() };
        var docOther = new Doctor { Id = Guid.NewGuid(), Name = "Dr. Other Tenant", Specialty = "General", TenantId = otherTenantId, UserId = Guid.NewGuid() };

        var patientA = new Patient { Id = Guid.NewGuid(), UserId = patientA_User.Id, Name = "Patient A", Phone = "111", TenantId = tenantId };
        var patientB = new Patient { Id = Guid.NewGuid(), UserId = patientB_User.Id, Name = "Patient B", Phone = "222", TenantId = tenantId };

        var visitB = new Visit { Id = Guid.NewGuid(), PatientId = patientB.Id, DoctorId = doc.Id, TenantId = tenantId, VisitType = VisitType.InitialConsultation, VisitDate = DateTime.UtcNow };
        var apptA = new PatientAppointment { Id = Guid.NewGuid(), DoctorId = doc.Id, UserId = patientA_User.Id, TenantId = tenantId, SlotDateTime = DateTime.UtcNow.AddDays(1), Status = AppointmentStatus.Pending, BookingReference = "APPT-A-CH", IsPaid = false };
        var apptOther = new PatientAppointment { Id = Guid.NewGuid(), DoctorId = docOther.Id, TenantId = otherTenantId, SlotDateTime = DateTime.UtcNow.AddDays(1), Status = AppointmentStatus.Confirmed, BookingReference = "APPT-OTHER-SECRET", PatientName = "Other Tenant Pt" };

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Tenants.Add(new Tenant { Id = otherTenantId, Name = "Other Clinic", IsActive = true, SubscriptionExpiry = DateTime.UtcNow.AddYears(1) });
            db.Users.AddRange(patientA_User, patientB_User);
            db.Doctors.AddRange(doc, docOther);
            db.Patients.AddRange(patientA, patientB);
            db.Visits.Add(visitB);
            db.Appointments.AddRange(apptA, apptOther);
            await db.SaveChangesAsync();
        }

        var tokenA = GenerateToken(patientA_User.Id, patientA_User.Email, UserRole.User, tenantId);
        var clientA = _factory.CreateClient();
        clientA.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);
        clientA.DefaultRequestHeaders.Add("X-Tenant-Id", tenantId.ToString());

        // 3a. Patient A attempts to read Patient B's visit
        var resReadB = await clientA.GetAsync($"/api/Visits/{visitB.Id}");
        Assert.True(resReadB.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound, $"Read B visit should be 403 or 404, got {resReadB.StatusCode}");

        // 3b. Patient A attempts to upload file to Patient B's visit
        var uploadContent = new MultipartFormDataContent();
        uploadContent.Add(new ByteArrayContent(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }), "file", "test.jpg");
        uploadContent.Add(new StringContent(visitB.Id.ToString()), "visitId");
        var resUploadB = await clientA.PostAsync("/api/Visits/upload-image", uploadContent);
        Assert.True(resUploadB.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized or HttpStatusCode.NotFound, $"Upload to B visit should fail, got {resUploadB.StatusCode}");

        // 3c. Patient A attempts to set IsPaid=true on their appointment
        var statusCmd = new UpdateAppointmentStatusCommand(apptA.Id, AppointmentStatus.Confirmed, IsPaid: true);
        var resPay = await clientA.PutAsJsonAsync($"/api/Appointments/{apptA.Id}/status", statusCmd);
        Assert.True(resPay.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest, $"Patient self-marking paid should fail, got {resPay.StatusCode}");

        // 3d. Patient A attempts to delete their own visit record
        var resDel = await clientA.DeleteAsync($"/api/Visits/{visitB.Id}");
        Assert.True(resDel.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized, $"Patient deleting visit should fail, got {resDel.StatusCode}");

        // 3e. Patient A attempts to access another tenant's data
        var reqCross = new HttpRequestMessage(HttpMethod.Get, $"/api/Appointments/my");
        reqCross.Headers.Add("X-Tenant-Id", otherTenantId.ToString());
        var resCross = await clientA.SendAsync(reqCross);
        Assert.Equal(HttpStatusCode.OK, resCross.StatusCode);
        var bodyCross = await resCross.Content.ReadAsStringAsync();
        Assert.DoesNotContain("APPT-OTHER-SECRET", bodyCross);
    }

    // ── Scenario 4: Legitimate patient journey ────────────────────────────────
    [Fact]
    public async Task Scenario4_LegitimatePatientJourney_SucceedsEndToEnd()
    {
        var tenantId = _factory.TestTenantId;
        var email = $"legit_patient_{Guid.NewGuid()}@test.com";

        // 1. Register & Login
        var regRes = await _client.PostAsJsonAsync("/api/Auth/register", new RegisterCommand("Legit Patient", email, "Password123!", tenantId));
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);

        var loginRes = await _client.PostAsJsonAsync("/api/Auth/login", new LoginCommand(email, "Password123!"));
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var authDto = await loginRes.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(authDto?.AccessToken);

        var patientClient = _factory.CreateClient();
        patientClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authDto.AccessToken);
        patientClient.DefaultRequestHeaders.Add("X-Tenant-Id", tenantId.ToString());

        // 2. Doctor setup with Schedule & Appointment Booking
        Guid doctorId;
        var slotDate = DateTime.UtcNow.Date.AddDays(3).AddHours(10);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var doc = new Doctor { Id = Guid.NewGuid(), Name = "Dr. Legit", Specialty = "Pediatrics", TenantId = tenantId, UserId = Guid.NewGuid() };
            db.Doctors.Add(doc);

            var schedule = new Schedule
            {
                Id = Guid.NewGuid(),
                DoctorId = doc.Id,
                TenantId = tenantId,
                DayOfWeek = (System.DayOfWeek)(int)slotDate.DayOfWeek,
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(17, 0, 0),
                SlotDurationMinutes = 30
            };
            db.Schedules.Add(schedule);
            await db.SaveChangesAsync();
            doctorId = doc.Id;
        }

        var bookCmd = new BookAppointmentCommand(doctorId, slotDate, "Regular checkup");
        var bookRes = await patientClient.PostAsJsonAsync("/api/Appointments/book", bookCmd);
        Assert.Equal(HttpStatusCode.Created, bookRes.StatusCode);

        // 3. View my appointments
        var myApptsRes = await patientClient.GetAsync("/api/Appointments/my");
        Assert.Equal(HttpStatusCode.OK, myApptsRes.StatusCode);
        var myAppts = await myApptsRes.Content.ReadAsStringAsync();
        Assert.Contains("Regular checkup", myAppts);

        // 4. Logout
        var logoutRes = await patientClient.PostAsync("/api/Auth/logout", null);
        Assert.Equal(HttpStatusCode.OK, logoutRes.StatusCode);
    }

    // ── Scenario 5: Legitimate staff journey & Role boundaries ────────────────
    [Fact]
    public async Task Scenario5_LegitimateStaffJourney_RoleBoundariesHold()
    {
        var tenantId = _factory.TestTenantId;
        var docUserId = Guid.NewGuid();
        var recUserId = Guid.NewGuid();
        var adminUserId = Guid.NewGuid();
        var docId = Guid.NewGuid();
        var patientId = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Doctors.Add(new Doctor { Id = docId, Name = "Dr. Staff Test", Specialty = "Internal", TenantId = tenantId, UserId = docUserId });
            db.Patients.Add(new Patient { Id = patientId, Name = "Staff Journey Patient", Phone = "999", TenantId = tenantId });
            await db.SaveChangesAsync();
        }

        var docToken = GenerateToken(docUserId, "doc@staff.com", UserRole.Doctor, tenantId);
        var recToken = GenerateToken(recUserId, "rec@staff.com", UserRole.Receptionist, tenantId);
        var adminToken = GenerateToken(adminUserId, "admin@staff.com", UserRole.Admin, tenantId);

        var docClient = _factory.CreateClient();
        docClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", docToken);
        docClient.DefaultRequestHeaders.Add("X-Tenant-Id", tenantId.ToString());

        var recClient = _factory.CreateClient();
        recClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", recToken);
        recClient.DefaultRequestHeaders.Add("X-Tenant-Id", tenantId.ToString());

        var adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        adminClient.DefaultRequestHeaders.Add("X-Tenant-Id", tenantId.ToString());

        // 1. Doctor creates visit
        var createVisitCmd = new CreateVisitCommand(patientId, docId, VisitType.RoutineCheckup, DateTime.UtcNow, "Fever", "Initial notes");
        var visitRes = await docClient.PostAsJsonAsync("/api/Visits", createVisitCmd);
        Assert.Equal(HttpStatusCode.OK, visitRes.StatusCode);
        var visitDto = await visitRes.Content.ReadFromJsonAsync<VisitSummaryDto>();
        Assert.NotNull(visitDto);

        // 2. Doctor adds prescription -> Returns 204 NoContent
        var rxCmd = new AddPrescriptionCommand(visitDto.Id, "Paracetamol", "500mg", "TID", "3 days");
        var rxRes = await docClient.PostAsJsonAsync($"/api/Visits/{visitDto.Id}/prescriptions", rxCmd);
        Assert.Equal(HttpStatusCode.NoContent, rxRes.StatusCode);

        // 3. Receptionist attempts to add prescription -> Must fail (403)
        var recRxRes = await recClient.PostAsJsonAsync($"/api/Visits/{visitDto.Id}/prescriptions", rxCmd);
        Assert.Equal(HttpStatusCode.Forbidden, recRxRes.StatusCode);

        // 4. Receptionist adds vitals -> Must succeed (204 NoContent)
        var vitalsCmd = new AddVitalsCommand(visitDto.Id, "120/80", 72, 37.0m, 70m, 175m, 98m, 100m);
        var vitalsRes = await recClient.PostAsJsonAsync($"/api/Visits/{visitDto.Id}/vitals", vitalsCmd);
        Assert.Equal(HttpStatusCode.NoContent, vitalsRes.StatusCode);

        // 5. Admin deletes the visit -> Must succeed (204 NoContent)
        var delRes = await adminClient.DeleteAsync($"/api/Visits/{visitDto.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delRes.StatusCode);
    }
}
