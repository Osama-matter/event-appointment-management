using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClinicBookingSystem.Application.Features.Visits;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Enums;
using ClinicBookingSystem.Infrastructure.Identity;
using ClinicBookingSystem.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ClinicBookingSystem.IntegrationTests;

public class VisitAuthorizationAndIdorTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public VisitAuthorizationAndIdorTests(CustomWebApplicationFactory factory)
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

    // ─── 1. Patient IDOR Prevention on Read & Mutation Endpoints ─────────────────

    [Fact]
    public async Task PatientA_AttemptingToAccessPatientBVisit_Returns403Forbidden()
    {
        Guid patientAUserId = Guid.NewGuid();
        Guid patientBUserId = Guid.NewGuid();
        Guid doctorUserId = Guid.NewGuid();
        Guid patientBVisitId = Guid.NewGuid();
        Guid patientBEntityId = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var doctor = new Doctor { Id = Guid.NewGuid(), Name = "Dr. Assigned", Specialty = "General", TenantId = _factory.TestTenantId, UserId = doctorUserId };
            var patientA = new Patient { Id = Guid.NewGuid(), UserId = patientAUserId, Name = "Patient A", Phone = "01100000001", TenantId = _factory.TestTenantId };
            var patientB = new Patient { Id = patientBEntityId, UserId = patientBUserId, Name = "Patient B", Phone = "01100000002", TenantId = _factory.TestTenantId };

            db.Doctors.Add(doctor);
            db.Patients.AddRange(patientA, patientB);

            var visitB = new Visit
            {
                Id = patientBVisitId,
                PatientId = patientB.Id,
                DoctorId = doctor.Id,
                VisitType = VisitType.InitialConsultation,
                VisitDate = DateTime.UtcNow,
                TenantId = _factory.TestTenantId,
                Symptoms = "Confidential symptoms of Patient B",
                Notes = "Confidential notes of Patient B"
            };
            db.Visits.Add(visitB);
            await db.SaveChangesAsync();
        }

        // Authenticate as Patient A
        var tokenA = GenerateToken(patientAUserId, UserRole.User);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);

        // 1. Patient A attempts to read Patient B's visit by ID -> 403 Forbidden
        var getByIdRes = await _client.GetAsync($"/api/Visits/{patientBVisitId}");
        Assert.Equal(HttpStatusCode.Forbidden, getByIdRes.StatusCode);

        // 2. Patient A attempts to read Patient B's visit list -> 403 Forbidden
        var getByPatientRes = await _client.GetAsync($"/api/Visits/patient/{patientBEntityId}");
        Assert.Equal(HttpStatusCode.Forbidden, getByPatientRes.StatusCode);

        // 3. Patient A attempts to update Patient B's visit -> 403 Forbidden
        var updateCommand = new UpdateComprehensiveVisitCommand(
            patientBVisitId, patientBEntityId, Guid.NewGuid(), VisitType.InitialConsultation,
            DateTime.UtcNow, "Tampered symptoms", "Tampered notes", null, null, null, null, null, null, null);
        var updateRes = await _client.PutAsJsonAsync($"/api/Visits/{patientBVisitId}", updateCommand);
        Assert.Equal(HttpStatusCode.Forbidden, updateRes.StatusCode);

        // 4. Patient A attempts to delete Patient B's visit -> 403 Forbidden
        var deleteRes = await _client.DeleteAsync($"/api/Visits/{patientBVisitId}");
        Assert.Equal(HttpStatusCode.Forbidden, deleteRes.StatusCode);

        // 5. Patient A attempts to add prescriptions -> 403 Forbidden
        var prescCommand = new AddPrescriptionCommand(patientBVisitId, "Amoxicillin", "500mg", "TID", "7 days");
        var prescRes = await _client.PostAsJsonAsync($"/api/Visits/{patientBVisitId}/prescriptions", prescCommand);
        Assert.Equal(HttpStatusCode.Forbidden, prescRes.StatusCode);

        // 6. Patient A attempts to add diagnoses -> 403 Forbidden
        var diagCommand = new AddDiagnosisCommand(patientBVisitId, "J00", "Acute nasopharyngitis");
        var diagRes = await _client.PostAsJsonAsync($"/api/Visits/{patientBVisitId}/diagnoses", diagCommand);
        Assert.Equal(HttpStatusCode.Forbidden, diagRes.StatusCode);

        // 7. Patient A attempts to add vitals -> 403 Forbidden
        var vitalsCommand = new AddVitalsCommand(patientBVisitId, "120/80", 72, 37.0m, 70m, 175m, 98m, 100m);
        var vitalsRes = await _client.PostAsJsonAsync($"/api/Visits/{patientBVisitId}/vitals", vitalsCommand);
        Assert.Equal(HttpStatusCode.Forbidden, vitalsRes.StatusCode);
    }

    // ─── 2. Receptionist Clinical Boundaries ─────────────────────────────────────

    [Fact]
    public async Task Receptionist_ClinicalBoundaryChecks_RestrictsPrescriptionsDiagnosesDeletions()
    {
        var receptionistUserId = Guid.NewGuid();
        var doctorUserId = Guid.NewGuid();
        var visitId = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var doctor = new Doctor { Id = Guid.NewGuid(), Name = "Dr. Clinic", Specialty = "Internal", TenantId = _factory.TestTenantId, UserId = doctorUserId };
            var patient = new Patient { Id = Guid.NewGuid(), Name = "Patient Clinic", Phone = "01200000000", TenantId = _factory.TestTenantId };
            db.Doctors.Add(doctor);
            db.Patients.Add(patient);

            var visit = new Visit
            {
                Id = visitId,
                PatientId = patient.Id,
                DoctorId = doctor.Id,
                VisitType = VisitType.InitialConsultation,
                VisitDate = DateTime.UtcNow,
                TenantId = _factory.TestTenantId
            };
            db.Visits.Add(visit);
            await db.SaveChangesAsync();
        }

        var receptionistToken = GenerateToken(receptionistUserId, UserRole.Receptionist);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", receptionistToken);

        // 1. Receptionist attempting to DELETE a medical visit -> 403 Forbidden
        var deleteRes = await _client.DeleteAsync($"/api/Visits/{visitId}");
        Assert.Equal(HttpStatusCode.Forbidden, deleteRes.StatusCode);

        // 2. Receptionist attempting to write Prescriptions -> 403 Forbidden
        var prescCommand = new AddPrescriptionCommand(visitId, "Ibuprofen", "400mg", "PRN", "3 days");
        var prescRes = await _client.PostAsJsonAsync($"/api/Visits/{visitId}/prescriptions", prescCommand);
        Assert.Equal(HttpStatusCode.Forbidden, prescRes.StatusCode);

        // 3. Receptionist attempting to write Diagnoses -> 403 Forbidden
        var diagCommand = new AddDiagnosisCommand(visitId, "K21.9", "GERD");
        var diagRes = await _client.PostAsJsonAsync($"/api/Visits/{visitId}/diagnoses", diagCommand);
        Assert.Equal(HttpStatusCode.Forbidden, diagRes.StatusCode);

        // 4. Receptionist recording triage vitals -> 204 NoContent (Allowed for Receptionists)
        var vitalsCommand = new AddVitalsCommand(visitId, "115/75", 70, 36.8m, 68m, 172m, 99m, 95m);
        var vitalsRes = await _client.PostAsJsonAsync($"/api/Visits/{visitId}/vitals", vitalsCommand);
        Assert.Equal(HttpStatusCode.NoContent, vitalsRes.StatusCode);
    }

    // ─── 3. Legitimate Patient & Assigned Doctor Access ──────────────────────────

    [Fact]
    public async Task LegitimatePatientAndAssignedDoctor_CanAccessVisit_Returns200OK()
    {
        var patientUserId = Guid.NewGuid();
        var doctorUserId = Guid.NewGuid();
        var visitId = Guid.NewGuid();
        var patientEntityId = Guid.NewGuid();
        var doctorEntityId = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var doctor = new Doctor { Id = doctorEntityId, Name = "Dr. Good", Specialty = "Cardiology", TenantId = _factory.TestTenantId, UserId = doctorUserId };
            var patient = new Patient { Id = patientEntityId, UserId = patientUserId, Name = "Legit Patient", Phone = "01500000000", TenantId = _factory.TestTenantId };
            db.Doctors.Add(doctor);
            db.Patients.Add(patient);

            var visit = new Visit
            {
                Id = visitId,
                PatientId = patient.Id,
                DoctorId = doctor.Id,
                VisitType = VisitType.InitialConsultation,
                VisitDate = DateTime.UtcNow,
                TenantId = _factory.TestTenantId,
                Symptoms = "Chest pain on exertion",
                Notes = "Refer for stress ECG"
            };
            db.Visits.Add(visit);
            await db.SaveChangesAsync();
        }

        // 1. Legitimate Patient reads own visit -> 200 OK
        var patientToken = GenerateToken(patientUserId, UserRole.User);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", patientToken);

        var patientGetById = await _client.GetAsync($"/api/Visits/{visitId}");
        Assert.Equal(HttpStatusCode.OK, patientGetById.StatusCode);
        var visitDto = await patientGetById.Content.ReadFromJsonAsync<VisitDetailDto>();
        Assert.NotNull(visitDto);
        Assert.Equal("Chest pain on exertion", visitDto.Symptoms);

        var patientGetList = await _client.GetAsync($"/api/Visits/patient/{patientEntityId}");
        Assert.Equal(HttpStatusCode.OK, patientGetList.StatusCode);

        // 2. Assigned Doctor reads and modifies visit -> 200 OK
        var doctorToken = GenerateToken(doctorUserId, UserRole.Doctor);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doctorToken);

        var doctorGetById = await _client.GetAsync($"/api/Visits/{visitId}");
        Assert.Equal(HttpStatusCode.OK, doctorGetById.StatusCode);

        var doctorPresc = await _client.PostAsJsonAsync($"/api/Visits/{visitId}/prescriptions",
            new AddPrescriptionCommand(visitId, "Aspirin", "81mg", "Once daily", "30 days"));
        Assert.Equal(HttpStatusCode.NoContent, doctorPresc.StatusCode);

        var doctorDiag = await _client.PostAsJsonAsync($"/api/Visits/{visitId}/diagnoses",
            new AddDiagnosisCommand(visitId, "I20.9", "Angina pectoris"));
        Assert.Equal(HttpStatusCode.NoContent, doctorDiag.StatusCode);
    }
}
