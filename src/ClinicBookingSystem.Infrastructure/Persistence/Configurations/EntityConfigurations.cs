using ClinicBookingSystem.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClinicBookingSystem.Infrastructure.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Name).IsRequired().HasMaxLength(100);
        builder.Property(u => u.Email).IsRequired().HasMaxLength(200);
        builder.HasIndex(u => u.Email).IsUnique();
        builder.Property(u => u.PasswordHash).IsRequired();
        builder.HasQueryFilter(u => !u.IsDeleted);
    }
}


public class PatientAppointmentConfiguration : IEntityTypeConfiguration<PatientAppointment>
{
    public void Configure(EntityTypeBuilder<PatientAppointment> builder)
    {
        builder.HasKey(a => a.Id);
        builder.HasOne(a => a.Doctor).WithMany(d => d.Appointments).HasForeignKey(a => a.DoctorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.User).WithMany(u => u.Appointments).HasForeignKey(a => a.UserId).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        builder.Property(a => a.BookingReference).IsRequired().HasMaxLength(20);
        builder.HasIndex(a => a.BookingReference).IsUnique();


        // Guest patient fields
        builder.Property(a => a.PatientName).HasMaxLength(100);
        builder.Property(a => a.PatientPhone).HasMaxLength(20);
        builder.Property(a => a.PatientEmail).HasMaxLength(200);

        builder.HasIndex(a => new { a.DoctorId, a.SlotDateTime })
            .HasFilter("[Status] != 2") // Status 2 is Cancelled
            .IsUnique();

        // HasQueryFilter for IsDeleted is handled by the combined filter in ApplicationDbContext.OnModelCreating
    }
}

public class DoctorConfiguration : IEntityTypeConfiguration<Doctor>
{
    public void Configure(EntityTypeBuilder<Doctor> builder)
    {
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Name).IsRequired().HasMaxLength(100);
        builder.Property(d => d.Specialty).IsRequired().HasMaxLength(100);
        // HasQueryFilter for IsDeleted is handled by the combined filter in ApplicationDbContext.OnModelCreating
        builder.HasOne(d => d.User).WithOne(u => u.Doctor).HasForeignKey<Doctor>(d => d.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ScheduleConfiguration : IEntityTypeConfiguration<Schedule>
{
    public void Configure(EntityTypeBuilder<Schedule> builder)
    {
        builder.HasKey(s => s.Id);
        builder.HasOne(s => s.Doctor).WithMany(d => d.Schedules).HasForeignKey(s => s.DoctorId);
        // HasQueryFilter for IsDeleted is handled by the combined filter in ApplicationDbContext.OnModelCreating
    }
}

public class BlockedSlotConfiguration : IEntityTypeConfiguration<BlockedSlot>
{
    public void Configure(EntityTypeBuilder<BlockedSlot> builder)
    {
        builder.HasKey(b => b.Id);
        builder.HasOne(b => b.Doctor).WithMany(d => d.BlockedSlots).HasForeignKey(b => b.DoctorId);
        // HasQueryFilter for IsDeleted is handled by the combined filter in ApplicationDbContext.OnModelCreating
    }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.HasKey(n => n.Id);
        builder.HasOne(n => n.User)
            .WithMany(u => u.Notifications)
            .HasForeignKey(n => n.UserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
        // HasQueryFilter for IsDeleted is handled by the combined filter in ApplicationDbContext.OnModelCreating
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.HasKey(a => a.Id);
        builder.HasQueryFilter(a => !a.IsDeleted);
    }
}


