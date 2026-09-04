using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Exceptions;
using ClinicBookingSystem.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ClinicBookingSystem.Infrastructure.Persistence.Repositories;

public class Repository<T> : IRepository<T> where T : BaseEntity
{
    protected readonly ApplicationDbContext _context;
    protected readonly DbSet<T> _dbSet;

    public Repository(ApplicationDbContext context)
    {
        _context = context;
        _dbSet = context.Set<T>();
    }

    public async Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default, params System.Linq.Expressions.Expression<Func<T, object>>[] includes)
    {
        var query = _dbSet.AsQueryable();
        if (includes != null) query = includes.Aggregate(query, (current, include) => current.Include(include));
        return await query.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    public async Task<IEnumerable<T>> GetAllAsync(
        System.Linq.Expressions.Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default,
        params System.Linq.Expressions.Expression<Func<T, object>>[] includes)
    {
        var query = _dbSet.AsQueryable();
        if (includes != null) query = includes.Aggregate(query, (current, include) => current.Include(include));
        if (predicate != null) query = query.Where(predicate);
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<(IEnumerable<T> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, 
        System.Linq.Expressions.Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default,
        params System.Linq.Expressions.Expression<Func<T, object>>[] includes)
    {
        var query = _dbSet.AsQueryable();
        if (includes != null) query = includes.Aggregate(query, (current, include) => current.Include(include));
        if (predicate != null) query = query.Where(predicate);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task AddAsync(T entity, CancellationToken cancellationToken = default)
        => await _dbSet.AddAsync(entity, cancellationToken);

    public Task UpdateAsync(T entity, CancellationToken cancellationToken = default)
    {
        _dbSet.Update(entity);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(T entity, CancellationToken cancellationToken = default)
    {
        entity.IsDeleted = true;
        _dbSet.Update(entity);
        return Task.CompletedTask;
    }
}

public class UnitOfWork : IUnitOfWork
{
    private readonly ApplicationDbContext _context;

    public UnitOfWork(ApplicationDbContext context)
    {
        _context = context;
        Tenants = new Repository<Tenant>(context);
        Users = new Repository<User>(context);
        RefreshTokens = new Repository<RefreshToken>(context);
        Appointments = new Repository<PatientAppointment>(context);
        Doctors = new Repository<Doctor>(context);
        Schedules = new Repository<Schedule>(context);
        BlockedSlots = new Repository<BlockedSlot>(context);
        Notifications = new Repository<Notification>(context);
        AuditLogs = new Repository<AuditLog>(context);

        Patients = new Repository<Patient>(context);
        Visits = new Repository<Visit>(context);
        Vitals = new Repository<Vitals>(context);
        Examinations = new Repository<Examination>(context);
        Diagnoses = new Repository<Diagnosis>(context);
        Prescriptions = new Repository<Prescription>(context);
        LabOrders = new Repository<LabOrder>(context);
        ImagingOrders = new Repository<ImagingOrder>(context);
        Results = new Repository<Result>(context);
    }

    public IRepository<Tenant> Tenants { get; }
    public IRepository<User> Users { get; }
    public IRepository<RefreshToken> RefreshTokens { get; }
    public IRepository<PatientAppointment> Appointments { get; }
    public IRepository<Doctor> Doctors { get; }
    public IRepository<Schedule> Schedules { get; }
    public IRepository<BlockedSlot> BlockedSlots { get; }
    public IRepository<Notification> Notifications { get; }
    public IRepository<AuditLog> AuditLogs { get; }

    public IRepository<Patient> Patients { get; }
    public IRepository<Visit> Visits { get; }
    public IRepository<Vitals> Vitals { get; }
    public IRepository<Examination> Examinations { get; }
    public IRepository<Diagnosis> Diagnoses { get; }
    public IRepository<Prescription> Prescriptions { get; }
    public IRepository<LabOrder> LabOrders { get; }
    public IRepository<ImagingOrder> ImagingOrders { get; }
    public IRepository<Result> Results { get; }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            var message = ex.InnerException?.Message ?? ex.Message;
            if (message.Contains("IX_PatientAppointments_DoctorId_SlotDateTime", StringComparison.OrdinalIgnoreCase) ||
                (message.Contains("DoctorId", StringComparison.OrdinalIgnoreCase) && message.Contains("SlotDateTime", StringComparison.OrdinalIgnoreCase)) ||
                (message.Contains("PatientAppointment", StringComparison.OrdinalIgnoreCase) && message.Contains("duplicate", StringComparison.OrdinalIgnoreCase)))
            {
                throw new SchedulingConflictException("This time slot is no longer available. Please choose a different slot.", ex);
            }

            throw;
        }
    }
}
