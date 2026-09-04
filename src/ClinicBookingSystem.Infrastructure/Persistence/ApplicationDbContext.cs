using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace ClinicBookingSystem.Infrastructure.Persistence;

public class ApplicationDbContext : DbContext
{
    private readonly ITenantProvider _tenantProvider;

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ITenantProvider tenantProvider) 
        : base(options) 
    {
        _tenantProvider = tenantProvider;
    }

    public Guid? CurrentTenantId => _tenantProvider.TenantId;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PatientAppointment> Appointments => Set<PatientAppointment>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<Schedule> Schedules => Set<Schedule>();
    public DbSet<BlockedSlot> BlockedSlots => Set<BlockedSlot>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // New Medical Entities
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Visit> Visits => Set<Visit>();
    public DbSet<Vitals> Vitals => Set<Vitals>();
    public DbSet<Examination> Examinations => Set<Examination>();
    public DbSet<Diagnosis> Diagnoses => Set<Diagnosis>();
    public DbSet<Drug> Drugs => Set<Drug>();
    public DbSet<Prescription> Prescriptions => Set<Prescription>();
    public DbSet<LabOrder> LabOrders => Set<LabOrder>();
    public DbSet<ImagingOrder> ImagingOrders => Set<ImagingOrder>();
    public DbSet<Result> Results => Set<Result>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        // Global Query Filters for Multi-Tenancy + Soft Delete
        // NOTE: User entity is excluded — login must find users by email regardless of tenant
        // NOTE: Strict Tenant Isolation: When CurrentTenantId is null (unauthenticated/guest without tenant context),
        //       zero rows are returned for ITenantEntity records to prevent cross-tenant data leakage.
        //       Combined filter: !IsDeleted && TenantId != null && TenantId == CurrentTenantId
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ITenantEntity).IsAssignableFrom(entityType.ClrType)
                && entityType.ClrType != typeof(User))
            {
                var parameter = Expression.Parameter(entityType.ClrType, "e");

                // !e.IsDeleted
                var isDeletedProp = Expression.Property(parameter, nameof(BaseEntity.IsDeleted));
                var notDeleted = Expression.Not(isDeletedProp);

                // e.TenantId != null && e.TenantId == CurrentTenantId
                var currentTenantIdExpr = Expression.Property(Expression.Constant(this), nameof(CurrentTenantId));
                var tenantProp = Expression.Property(parameter, nameof(ITenantEntity.TenantId));
                var nullGuid = Expression.Constant(null, typeof(Guid?));
                var tenantNotNull = Expression.NotEqual(tenantProp, nullGuid);
                var tenantMatch = Expression.Equal(tenantProp, currentTenantIdExpr);
                var tenantFilter = Expression.AndAlso(tenantNotNull, tenantMatch);

                // Combine: !IsDeleted && TenantId != null && TenantId == CurrentTenantId
                var body = Expression.AndAlso(notDeleted, tenantFilter);
                var filter = Expression.Lambda(body, parameter);
                entityType.SetQueryFilter(filter);
            }
        }
    }

    private static readonly object _slotLock = new();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Modified)
                entry.Entity.UpdatedAt = DateTime.UtcNow;
        }

        foreach (var entry in ChangeTracker.Entries<ITenantEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Property(nameof(ITenantEntity.TenantId)).CurrentValue == null)
                {
                    entry.Property(nameof(ITenantEntity.TenantId)).CurrentValue = _tenantProvider.TenantId;
                }
            }
        }

        // Enforce filtered unique constraint (DoctorId + SlotDateTime where Status != Cancelled)
        // for providers that don't enforce DB-level unique indexes (e.g. InMemoryDatabase)
        lock (_slotLock)
        {
            var activeAppointments = ChangeTracker.Entries<PatientAppointment>()
                .Where(e => (e.State == EntityState.Added || e.State == EntityState.Modified)
                            && e.Entity.Status != Domain.Enums.AppointmentStatus.Cancelled
                            && !e.Entity.IsDeleted)
                .Select(e => e.Entity)
                .ToList();

            if (activeAppointments.Count != 0)
            {
                foreach (var appt in activeAppointments)
                {
                    var conflict = Appointments.IgnoreQueryFilters()
                        .Any(a => a.Id != appt.Id
                                  && a.DoctorId == appt.DoctorId
                                  && a.SlotDateTime == appt.SlotDateTime
                                  && a.Status != Domain.Enums.AppointmentStatus.Cancelled
                                  && !a.IsDeleted);

                    if (conflict)
                    {
                        throw new DbUpdateException(
                            "Violation of UNIQUE KEY constraint 'IX_PatientAppointments_DoctorId_SlotDateTime'. Cannot insert duplicate key in object 'dbo.PatientAppointments'.",
                            new Exception("Violation of UNIQUE KEY constraint 'IX_PatientAppointments_DoctorId_SlotDateTime'."));
                    }
                }
            }

            return base.SaveChangesAsync(cancellationToken);
        }
    }
}
