using ClinicBookingSystem.Domain.Enums;

namespace ClinicBookingSystem.Domain.Entities;

public class User : BaseEntity
{
    public Guid? TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.User;
    public string? PhoneNumber { get; set; }
    public bool SmsNotificationsEnabled { get; set; } = false;

    public Guid? DoctorId { get; set; }


    // Navigation
    public Tenant? Tenant { get; set; }
    public ICollection<PatientAppointment> Appointments { get; set; } = new List<PatientAppointment>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    public Doctor? Doctor { get; set; }
}
