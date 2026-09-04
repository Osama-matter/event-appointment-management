using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Enums;
using ClinicBookingSystem.Infrastructure.Identity;
using ClinicBookingSystem.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ClinicBookingSystem.IntegrationTests;

public class FileSecurityTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public FileSecurityTests(CustomWebApplicationFactory factory)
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
        return tokenService.GenerateAccessToken(userId, $"{role}@test.com", role, tenantId ?? _factory.TestTenantId);
    }

    private MultipartFormDataContent CreateFileContent(byte[] fileBytes, string fileName, string contentType)
    {
        var content = new MultipartFormDataContent();
        var byteContent = new ByteArrayContent(fileBytes);
        byteContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        content.Add(byteContent, "file", fileName);
        return content;
    }

    // ─── 1. Extension & MIME Allowlist Validation Tests ─────────────────────────

    [Theory]
    [InlineData("exploit.html", "text/html", "<html><script>alert(1)</script></html>")]
    [InlineData("malware.exe", "application/x-msdownload", "MZ\x90\x00\x03\x00\x00\x00")]
    [InlineData("vector.svg", "image/svg+xml", "<svg onload=alert(1)></svg>")]
    [InlineData("script.js", "application/javascript", "console.log('pwned')")]
    [InlineData("payload.bat", "text/plain", "@echo off\r\ndel /f /q C:\\")]
    public async Task UploadMedicalFile_DisallowedExtension_Returns400BadRequest(string fileName, string mimeType, string payload)
    {
        var token = GenerateToken(Guid.NewGuid(), UserRole.Doctor);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var content = CreateFileContent(Encoding.UTF8.GetBytes(payload), fileName, mimeType);
        var response = await _client.PostAsync("/api/Visits/upload-image", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ─── 2. Magic Byte Content Inspection Tests ─────────────────────────────────

    [Fact]
    public async Task UploadMedicalFile_FakePngWithHtmlContent_Returns400BadRequest()
    {
        var token = GenerateToken(Guid.NewGuid(), UserRole.Doctor);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Name is .png, but content is HTML
        var fakePngBytes = Encoding.UTF8.GetBytes("<html><body><script>alert('xss')</script></body></html>");
        var content = CreateFileContent(fakePngBytes, "scan.png", "image/png");

        var response = await _client.PostAsync("/api/Visits/upload-image", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UploadMedicalFile_FakePdfWithPhpContent_Returns400BadRequest()
    {
        var token = GenerateToken(Guid.NewGuid(), UserRole.Doctor);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Name is .pdf, but content is PHP
        var fakePdfBytes = Encoding.UTF8.GetBytes("<?php phpinfo(); ?>");
        var content = CreateFileContent(fakePdfBytes, "report.pdf", "application/pdf");

        var response = await _client.PostAsync("/api/Visits/upload-image", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ─── 3. Valid Upload Stored Outside wwwroot ──────────────────────────────────

    [Fact]
    public async Task UploadMedicalFile_ValidPng_StoredOutsideWwwrootAndReturnsSecureUrl()
    {
        var token = GenerateToken(Guid.NewGuid(), UserRole.Doctor);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Valid PNG header: 89 50 4E 47 0D 0A 1A 0A + dummy IHDR chunk
        var validPngBytes = new byte[] {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
            0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
            0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89
        };

        var content = CreateFileContent(validPngBytes, "patient_xray.png", "image/png");
        var response = await _client.PostAsync("/api/Visits/upload-image", content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var responseJson = await response.Content.ReadFromJsonAsync<JsonElement>();
        var url = responseJson.GetProperty("url").GetString();

        Assert.NotNull(url);
        Assert.StartsWith("/api/Visits/files/", url);

        var fileId = Path.GetFileName(url);

        // Verify physical file exists in Storage/uploads/visits and NOT in wwwroot/uploads/visits
        var env = _factory.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>();
        var storagePath = Path.Combine(env.ContentRootPath, "Storage", "uploads", "visits", fileId);
        var wwwrootPath = Path.Combine(env.ContentRootPath, "wwwroot", "uploads", "visits", fileId);

        Assert.True(File.Exists(storagePath), $"Expected file to exist at {storagePath}");
        Assert.False(File.Exists(wwwrootPath), $"File should NOT exist in wwwroot at {wwwrootPath}");
    }

    // ─── 4. Direct Static Access Blocked Tests ──────────────────────────────────

    [Fact]
    public async Task GetDirectStaticFile_Returns404NotFound()
    {
        _client.DefaultRequestHeaders.Authorization = null;
        var response = await _client.GetAsync("/uploads/visits/nonexistent_or_stored_file.png");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ─── 5. Authenticated Download Access Control Tests ─────────────────────────

    [Fact]
    public async Task GetMedicalFile_Unauthenticated_Returns401Unauthorized()
    {
        _client.DefaultRequestHeaders.Authorization = null;
        var response = await _client.GetAsync("/api/Visits/files/some_file_id.png");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetMedicalFile_UnrelatedPatient_Returns403Forbidden()
    {
        // 1. Upload valid file as doctor
        var doctorUserId = Guid.NewGuid();
        var doctorToken = GenerateToken(doctorUserId, UserRole.Doctor);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doctorToken);

        var validPdfBytes = Encoding.UTF8.GetBytes("%PDF-1.4 sample pdf content for medical test");
        var content = CreateFileContent(validPdfBytes, "confidential_scan.pdf", "application/pdf");
        var uploadRes = await _client.PostAsync("/api/Visits/upload-image", content);
        var json = await uploadRes.Content.ReadFromJsonAsync<JsonElement>();
        var fileUrl = json.GetProperty("url").GetString()!;
        var fileId = Path.GetFileName(fileUrl);

        // 2. Link this file to a Visit belonging to Doctor A and Patient A
        var owningPatientUserId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var doctor = new Doctor { Id = Guid.NewGuid(), Name = "Dr. Assigned", Specialty = "General", TenantId = _factory.TestTenantId, UserId = doctorUserId };
            var owningPatient = new Patient { Id = owningPatientUserId, Name = "Alice Owner", Phone = "01000000001", TenantId = _factory.TestTenantId };
            db.Doctors.Add(doctor);
            db.Patients.Add(owningPatient);

            var visit = new Visit
            {
                Id = Guid.NewGuid(),
                DoctorId = doctor.Id,
                PatientId = owningPatient.Id,
                VisitType = VisitType.InitialConsultation,
                VisitDate = DateTime.UtcNow,
                TenantId = _factory.TestTenantId
            };
            db.Visits.Add(visit);

            var imagingOrder = new ImagingOrder
            {
                Id = Guid.NewGuid(),
                VisitId = visit.Id,
                ImageUrl = fileUrl,
                ImagingType = "MRI",
                TenantId = _factory.TestTenantId
            };
            db.ImagingOrders.Add(imagingOrder);
            await db.SaveChangesAsync();
        }

        // 3. Unrelated Patient B attempts to download the file
        var unrelatedPatientUserId = Guid.NewGuid();
        var unrelatedToken = GenerateToken(unrelatedPatientUserId, UserRole.User);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", unrelatedToken);

        var downloadRes = await _client.GetAsync($"/api/Visits/files/{fileId}");
        Assert.Equal(HttpStatusCode.Forbidden, downloadRes.StatusCode);
    }

    [Fact]
    public async Task GetMedicalFile_OwningPatientAndAssignedDoctor_Returns200OK()
    {
        // 1. Upload valid JPEG
        var doctorUserId = Guid.NewGuid();
        var doctorToken = GenerateToken(doctorUserId, UserRole.Doctor);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doctorToken);

        var validJpgBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01 };
        var content = CreateFileContent(validJpgBytes, "xray.jpg", "image/jpeg");
        var uploadRes = await _client.PostAsync("/api/Visits/upload-image", content);
        var json = await uploadRes.Content.ReadFromJsonAsync<JsonElement>();
        var fileUrl = json.GetProperty("url").GetString()!;
        var fileId = Path.GetFileName(fileUrl);

        // 2. Link file to Visit
        var owningPatientUserId = Guid.NewGuid();
        Guid doctorEntityId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var doctor = new Doctor { Id = doctorEntityId, Name = "Dr. Bob", Specialty = "Orthopedics", TenantId = _factory.TestTenantId, UserId = doctorUserId };
            var owningPatient = new Patient { Id = owningPatientUserId, Name = "Charlie Patient", Phone = "01099999999", TenantId = _factory.TestTenantId };
            db.Doctors.Add(doctor);
            db.Patients.Add(owningPatient);

            var visit = new Visit
            {
                Id = Guid.NewGuid(),
                DoctorId = doctor.Id,
                PatientId = owningPatient.Id,
                VisitType = VisitType.InitialConsultation,
                VisitDate = DateTime.UtcNow,
                TenantId = _factory.TestTenantId
            };
            db.Visits.Add(visit);

            var result = new Result
            {
                Id = Guid.NewGuid(),
                VisitId = visit.Id,
                ImageUrl = fileUrl,
                ImagingResult = "Normal bone structure",
                TenantId = _factory.TestTenantId
            };
            db.Results.Add(result);
            await db.SaveChangesAsync();
        }

        // 3. Assigned Doctor downloads -> 200 OK
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doctorToken);
        var doctorDownload = await _client.GetAsync($"/api/Visits/files/{fileId}");
        Assert.Equal(HttpStatusCode.OK, doctorDownload.StatusCode);
        Assert.Equal("image/jpeg", doctorDownload.Content.Headers.ContentType?.MediaType);

        // 4. Owning Patient downloads -> 200 OK
        var patientToken = GenerateToken(owningPatientUserId, UserRole.User);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", patientToken);
        var patientDownload = await _client.GetAsync($"/api/Visits/files/{fileId}");
        Assert.Equal(HttpStatusCode.OK, patientDownload.StatusCode);
        var downloadedBytes = await patientDownload.Content.ReadAsByteArrayAsync();
        Assert.Equal(validJpgBytes, downloadedBytes);

        // 5. SuperAdmin downloads -> 200 OK
        var adminToken = GenerateToken(Guid.NewGuid(), UserRole.SuperAdmin);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var adminDownload = await _client.GetAsync($"/api/Visits/files/{fileId}");
        Assert.Equal(HttpStatusCode.OK, adminDownload.StatusCode);
    }
}
