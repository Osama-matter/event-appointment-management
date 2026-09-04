using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Enums;
using ClinicBookingSystem.Infrastructure.Persistence;
using ClinicBookingSystem.Infrastructure.Services.Background;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace ClinicBookingSystem.IntegrationTests;

public class ReminderJobTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ReminderJobTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.EnsureSeeded();
    }

    [Fact]
    public async Task ReminderJob_WithMixedRegisteredAndGuestAppointments_CompletesSuccessfully_SendsAndDeduplicatesReminders()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var tenantId = _factory.TestTenantId;

        // 1. Seed Doctor
        var doctorUserId = Guid.NewGuid();
        var docUser = new User
        {
            Id = doctorUserId,
            Email = $"doc_reminders_{Guid.NewGuid()}@test.com",
            Name = "Dr. Reminder Test",
            Role = UserRole.Doctor,
            TenantId = tenantId
        };

        var doctor = new Doctor
        {
            Id = Guid.NewGuid(),
            Name = docUser.Name,
            Specialty = "General",
            UserId = docUser.Id,
            TenantId = tenantId,
            IsActive = true
        };

        // 2. Seed Registered User
        var patientUserId = Guid.NewGuid();
        var regUser = new User
        {
            Id = patientUserId,
            Email = $"patient_reg_{Guid.NewGuid()}@test.com",
            Name = "Registered Patient",
            Role = UserRole.User,
            TenantId = tenantId
        };

        db.Users.AddRange(docUser, regUser);
        db.Doctors.Add(doctor);
        await db.SaveChangesAsync();

        var now = DateTime.UtcNow;
        // In 23.5 hours (within the 24h window: slotDateTime <= in24h && slotDateTime > in23h)
        var targetSlotTime = now.AddHours(23).AddMinutes(30);

        // 3. Seed Registered User Appointment (24h reminder window)
        var regAppointment = new PatientAppointment
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DoctorId = doctor.Id,
            UserId = regUser.Id,
            SlotDateTime = targetSlotTime,
            Status = AppointmentStatus.Confirmed,
            BookingReference = "REG-" + Guid.NewGuid().ToString("N")[..8].ToUpper(),
            Notes = "Registered user checkup"
        };

        // 4. Seed Guest Appointment (24h reminder window, UserId is null)
        var guestEmail = $"guest_{Guid.NewGuid()}@example.com";
        var guestAppointment = new PatientAppointment
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DoctorId = doctor.Id,
            UserId = null,
            PatientName = "Guest Patient",
            PatientEmail = guestEmail,
            PatientPhone = "01099998888",
            SlotDateTime = targetSlotTime,
            Status = AppointmentStatus.Confirmed,
            BookingReference = "GST-" + Guid.NewGuid().ToString("N")[..8].ToUpper(),
            Notes = "Guest patient checkup"
        };

        // 5. Seed Out-of-window Appointment (48h away)
        var futureAppointment = new PatientAppointment
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DoctorId = doctor.Id,
            UserId = null,
            PatientName = "Future Guest",
            PatientEmail = $"future_{Guid.NewGuid()}@example.com",
            SlotDateTime = now.AddHours(48),
            Status = AppointmentStatus.Confirmed,
            BookingReference = "FUT-" + Guid.NewGuid().ToString("N")[..8].ToUpper()
        };

        db.Appointments.AddRange(regAppointment, guestAppointment, futureAppointment);
        await db.SaveChangesAsync();

        // Setup Mock Email Service to track invocations
        var emailMock = new Mock<IEmailService>();
        var job = new ReminderJob(db, emailMock.Object, NullLogger<ReminderJob>.Instance);

        // ── First Execution ──────────────────────────────────────────────────────────
        // Must complete without throwing any DbUpdateException or FK violation
        var firstRunException = await Record.ExceptionAsync(() => job.SendRemindersAsync());
        Assert.Null(firstRunException);

        // Verify email was sent to registered user
        emailMock.Verify(e => e.SendReminderAsync(
            regUser.Email,
            It.Is<string>(s => s.Contains("Dr. Reminder Test")),
            regAppointment.SlotDateTime,
            It.IsAny<CancellationToken>()
        ), Times.Once, "Reminder email must be sent to registered user.");

        // Verify email was sent to guest user
        emailMock.Verify(e => e.SendReminderAsync(
            guestEmail,
            It.Is<string>(s => s.Contains("Dr. Reminder Test")),
            guestAppointment.SlotDateTime,
            It.IsAny<CancellationToken>()
        ), Times.Once, "Reminder email must be sent to guest user.");

        // Verify future appointment did not receive an email
        emailMock.Verify(e => e.SendReminderAsync(
            futureAppointment.PatientEmail,
            It.IsAny<string>(),
            It.IsAny<DateTime>(),
            It.IsAny<CancellationToken>()
        ), Times.Never);

        // Verify Notification records in DB
        var regRefKey = $"appt-reminder-24h-{regAppointment.Id}";
        var guestRefKey = $"appt-reminder-24h-{guestAppointment.Id}";

        var notifications = await db.Notifications
            .IgnoreQueryFilters()
            .Where(n => n.Message.Contains(regRefKey) || n.Message.Contains(guestRefKey))
            .ToListAsync();

        Assert.Equal(2, notifications.Count);

        var regNotification = notifications.Single(n => n.Message.Contains(regRefKey));
        Assert.Equal(regUser.Id, regNotification.UserId);
        Assert.Equal(tenantId, regNotification.TenantId);
        Assert.Equal(NotificationType.Email, regNotification.Type);

        var guestNotification = notifications.Single(n => n.Message.Contains(guestRefKey));
        Assert.Null(guestNotification.UserId);
        Assert.Equal(guestEmail, guestNotification.GuestEmail);
        Assert.Equal(tenantId, guestNotification.TenantId);
        Assert.Equal(NotificationType.Email, guestNotification.Type);

        // ── Second Execution (Idempotency & Deduplication) ───────────────────────────
        emailMock.Invocations.Clear();

        var secondRunException = await Record.ExceptionAsync(() => job.SendRemindersAsync());
        Assert.Null(secondRunException);

        // Assert no additional emails were sent to registered user
        emailMock.Verify(e => e.SendReminderAsync(
            regUser.Email,
            It.IsAny<string>(),
            It.IsAny<DateTime>(),
            It.IsAny<CancellationToken>()
        ), Times.Never, "No duplicate reminder email should be sent to registered user on re-run.");

        // Assert no additional emails were sent to guest user
        emailMock.Verify(e => e.SendReminderAsync(
            guestEmail,
            It.IsAny<string>(),
            It.IsAny<DateTime>(),
            It.IsAny<CancellationToken>()
        ), Times.Never, "No duplicate reminder email should be sent to guest user on re-run.");

        // DB notifications count must remain exactly 2
        var notificationsAfterSecondRun = await db.Notifications
            .IgnoreQueryFilters()
            .Where(n => n.Message.Contains(regRefKey) || n.Message.Contains(guestRefKey))
            .ToListAsync();

        Assert.Equal(2, notificationsAfterSecondRun.Count);
    }
}
