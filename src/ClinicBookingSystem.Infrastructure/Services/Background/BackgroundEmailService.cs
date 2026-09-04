using ClinicBookingSystem.Application.Interfaces;
using Hangfire;

namespace ClinicBookingSystem.Infrastructure.Services.Background;

public class BackgroundEmailService : IBackgroundEmailService
{
    private readonly IBackgroundJobClient _backgroundJobs;

    public BackgroundEmailService(IBackgroundJobClient backgroundJobs)
    {
        _backgroundJobs = backgroundJobs;
    }

    public void EnqueueBookingConfirmation(string to, string doctorName, DateTime slotDate)
    {
        if (string.IsNullOrWhiteSpace(to)) return;
        _backgroundJobs.Enqueue<IEmailService>(svc => svc.SendBookingConfirmationAsync(to, doctorName, slotDate, CancellationToken.None));
    }

    public void EnqueueReminder(string to, string title, DateTime date)
    {
        if (string.IsNullOrWhiteSpace(to)) return;
        _backgroundJobs.Enqueue<IEmailService>(svc => svc.SendReminderAsync(to, title, date, CancellationToken.None));
    }

    public void EnqueueCustomEmail(string to, string subject, string htmlBody)
    {
        if (string.IsNullOrWhiteSpace(to)) return;
        _backgroundJobs.Enqueue<IEmailService>(svc => svc.SendAsync(to, subject, htmlBody, CancellationToken.None));
    }
}
