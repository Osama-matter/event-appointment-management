using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Infrastructure.Services.Background;
using Hangfire;
using Moq;
using Xunit;

namespace ClinicBookingSystem.IntegrationTests;

public class BackgroundEmailServiceTests
{
    [Fact]
    public void EnqueueBookingConfirmation_EnqueuesHangfireBackgroundJob()
    {
        var jobClientMock = new Mock<IBackgroundJobClient>();
        var service = new BackgroundEmailService(jobClientMock.Object);

        service.EnqueueBookingConfirmation("patient@test.com", "Dr. Smith", DateTime.UtcNow.AddDays(1));

        jobClientMock.Verify(c => c.Create(
            It.Is<Hangfire.Common.Job>(job => job.Method.Name == nameof(IEmailService.SendBookingConfirmationAsync)),
            It.IsAny<Hangfire.States.IState>()
        ), Times.Once);
    }

    [Fact]
    public void EnqueueCustomEmail_EnqueuesHangfireBackgroundJob()
    {
        var jobClientMock = new Mock<IBackgroundJobClient>();
        var service = new BackgroundEmailService(jobClientMock.Object);

        service.EnqueueCustomEmail("patient@test.com", "Test Subject", "<p>Body</p>");

        jobClientMock.Verify(c => c.Create(
            It.Is<Hangfire.Common.Job>(job => job.Method.Name == nameof(IEmailService.SendAsync)),
            It.IsAny<Hangfire.States.IState>()
        ), Times.Once);
    }

    [Fact]
    public void EnqueueReminder_EnqueuesHangfireBackgroundJob()
    {
        var jobClientMock = new Mock<IBackgroundJobClient>();
        var service = new BackgroundEmailService(jobClientMock.Object);

        service.EnqueueReminder("patient@test.com", "Appointment Reminder", DateTime.UtcNow.AddHours(24));

        jobClientMock.Verify(c => c.Create(
            It.Is<Hangfire.Common.Job>(job => job.Method.Name == nameof(IEmailService.SendReminderAsync)),
            It.IsAny<Hangfire.States.IState>()
        ), Times.Once);
    }

    [Fact]
    public void EnqueueWithEmptyEmail_DoesNotEnqueueJob()
    {
        var jobClientMock = new Mock<IBackgroundJobClient>();
        var service = new BackgroundEmailService(jobClientMock.Object);

        service.EnqueueBookingConfirmation("", "Dr. Smith", DateTime.UtcNow.AddDays(1));
        service.EnqueueCustomEmail("   ", "Subject", "Body");
        service.EnqueueReminder(null!, "Reminder", DateTime.UtcNow);

        jobClientMock.Verify(c => c.Create(It.IsAny<Hangfire.Common.Job>(), It.IsAny<Hangfire.States.IState>()), Times.Never);
    }
}
