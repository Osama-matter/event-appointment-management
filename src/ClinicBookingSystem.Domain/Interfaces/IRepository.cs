using ClinicBookingSystem.Domain.Entities;

namespace ClinicBookingSystem.Domain.Interfaces;

public interface IRepository<T> where T : BaseEntity
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default, params System.Linq.Expressions.Expression<Func<T, object>>[] includes);
    Task<IEnumerable<T>> GetAllAsync(
        System.Linq.Expressions.Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default,
        params System.Linq.Expressions.Expression<Func<T, object>>[] includes);
    Task<(IEnumerable<T> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, 
        System.Linq.Expressions.Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default,
        params System.Linq.Expressions.Expression<Func<T, object>>[] includes);
    Task AddAsync(T entity, CancellationToken cancellationToken = default);
    Task UpdateAsync(T entity, CancellationToken cancellationToken = default);
    Task DeleteAsync(T entity, CancellationToken cancellationToken = default);
}

public interface IUnitOfWork
{
    IRepository<Tenant> Tenants { get; }
    IRepository<User> Users { get; }
    IRepository<RefreshToken> RefreshTokens { get; }
    IRepository<PatientAppointment> Appointments { get; }
    IRepository<Doctor> Doctors { get; }
    IRepository<Schedule> Schedules { get; }
    IRepository<BlockedSlot> BlockedSlots { get; }
    IRepository<Notification> Notifications { get; }
    IRepository<AuditLog> AuditLogs { get; }
    
    // Medical System
    IRepository<Patient> Patients { get; }
    IRepository<Visit> Visits { get; }
    IRepository<Vitals> Vitals { get; }
    IRepository<Examination> Examinations { get; }
    IRepository<Diagnosis> Diagnoses { get; }
    IRepository<Prescription> Prescriptions { get; }
    IRepository<LabOrder> LabOrders { get; }
    IRepository<ImagingOrder> ImagingOrders { get; }
    IRepository<Result> Results { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
