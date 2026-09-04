using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Enums;
using ClinicBookingSystem.Domain.Exceptions;
using ClinicBookingSystem.Domain.Interfaces;
using MediatR;

namespace ClinicBookingSystem.Application.Features.Appointments;

// ── DTOs ──────────────────────────────────────────────
public record AppointmentDto(
    Guid Id,
    Guid DoctorId,
    string DoctorName,
    DateTime SlotDateTime,
    AppointmentStatus Status,
    string BookingReference,
    string? Notes,
    string PatientName,
    string PatientPhone,
    DateTime CreatedAt,
    bool IsPaid = false
);

public record PublicAppointmentDto(
    Guid Id,
    Guid DoctorId,
    string BookingReference,
    string DoctorName,
    DateTime SlotDateTime,
    AppointmentStatus Status,
    DateTime CreatedAt,
    bool IsPaid = false
);

public record PublicAppointmentSearchDto(
    Guid Id,
    string BookingReference,
    string DoctorName,
    DateTime SlotDateTime,
    AppointmentStatus Status,
    DateTime CreatedAt,
    string PatientName,
    string PatientPhone,
    bool IsPaid = false
);

// ── Commands ──────────────────────────────────────────
public record BookAppointmentCommand(
    Guid DoctorId,
    DateTime SlotDateTime,
    string? Notes
) : IRequest<AppointmentDto>;

public record PublicBookAppointmentCommand(
    string PatientName,
    string PatientPhone,
    string PatientEmail,
    Guid DoctorId,
    DateTime SlotDateTime,
    string? Notes
) : IRequest<PublicAppointmentDto>;

public record PublicCancelAppointmentCommand(
    string BookingReference,
    string Phone
) : IRequest<Unit>;

public record PublicRescheduleAppointmentCommand(
    string BookingReference,
    string Phone,
    DateTime NewSlotDateTime
) : IRequest<PublicAppointmentDto>;

public record UpdateAppointmentStatusCommand(Guid AppointmentId, AppointmentStatus? NewStatus, bool? IsPaid) : IRequest<Unit>;

public record CancelAppointmentCommand(Guid AppointmentId) : IRequest<Unit>;

// ── Queries ───────────────────────────────────────────
public record GetMyAppointmentsQuery(AppointmentStatus? Status) : IRequest<IEnumerable<AppointmentDto>>;

public record LookupAppointmentByReferenceQuery(string? BookingReference, string? Phone) : IRequest<PublicAppointmentDto>;
public record SearchPublicAppointmentsQuery(string? Name, string? Phone) : IRequest<IEnumerable<PublicAppointmentSearchDto>>;

// ── Handlers ──────────────────────────────────────────

// ── Authenticated booking handler ─────────────────────
public class BookAppointmentCommandHandler : IRequestHandler<BookAppointmentCommand, AppointmentDto>
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly IBackgroundEmailService _backgroundEmailService;

    public BookAppointmentCommandHandler(IUnitOfWork uow, ICurrentUserService currentUser, IBackgroundEmailService backgroundEmailService)
    {
        _uow = uow;
        _currentUser = currentUser;
        _backgroundEmailService = backgroundEmailService;
    }

    public async Task<AppointmentDto> Handle(BookAppointmentCommand request, CancellationToken cancellationToken)
    {
        var doctor = await _uow.Doctors.GetByIdAsync(request.DoctorId, cancellationToken)
            ?? throw new NotFoundException(nameof(Doctor), request.DoctorId);

        if (!doctor.IsActive)
            throw new DomainException("Doctor is not active.");

        if (request.SlotDateTime < DateTime.UtcNow)
            throw new DomainException("Cannot book an appointment in the past.");

        // Check if doctor has a schedule for this day
        var schedules = await _uow.Schedules.GetAllAsync(
            s => s.DoctorId == request.DoctorId && s.DayOfWeek == request.SlotDateTime.DayOfWeek,
            cancellationToken);

        var schedule = schedules.FirstOrDefault();
        if (schedule == null)
            throw new DomainException("Doctor is not available on this day.");

        // Check if requested time falls within working hours
        var timeOfDay = request.SlotDateTime.TimeOfDay;
        if (timeOfDay < schedule.StartTime || timeOfDay >= schedule.EndTime)
            throw new DomainException("The requested slot is outside the doctor's working hours.");

        // Check for blocked slots
        var isBlocked = await _uow.BlockedSlots.GetAllAsync(
            b => b.DoctorId == request.DoctorId && request.SlotDateTime >= b.StartTime && request.SlotDateTime < b.EndTime,
            cancellationToken);

        if (isBlocked.Any())
            throw new SchedulingConflictException("This time slot is blocked.");

        // Check for existing appointments at this slot (Doctor side)
        var doctorConflict = await _uow.Appointments.GetAllAsync(
            a => a.DoctorId == request.DoctorId && a.SlotDateTime == request.SlotDateTime && a.Status != AppointmentStatus.Cancelled,
            cancellationToken);

        if (doctorConflict.Any())
            throw new SchedulingConflictException("This doctor is already booked for this slot.");

        // Check for existing appointments at this slot (Patient side)
        var userId = _currentUser.UserId!.Value;
        var patientConflict = await _uow.Appointments.GetAllAsync(
            a => a.UserId == userId && a.SlotDateTime == request.SlotDateTime && a.Status != AppointmentStatus.Cancelled,
            cancellationToken);

        if (patientConflict.Any())
            throw new SchedulingConflictException("You already have another appointment at this time.");

        var patientAppointment = new PatientAppointment
        {
            DoctorId = request.DoctorId,
            UserId = _currentUser.UserId!.Value,
            SlotDateTime = request.SlotDateTime,
            Status = AppointmentStatus.Pending,
            BookingReference = GenerateBookingReference(),
            Notes = request.Notes
        };

        await _uow.Appointments.AddAsync(patientAppointment, cancellationToken);
        try
        {
            await _uow.SaveChangesAsync(cancellationToken);
        }
        catch (SchedulingConflictException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not DomainException)
        {
            throw new SchedulingConflictException("This time slot has just been booked by another user. Please choose a different slot.", ex);
        }

        // ── Notifications ─────────────────────────────────
        var patientName = _currentUser.Email ?? "Patient";
        var notificationMessage = $"New Appointment: {patientName} with Dr. {doctor.Name} on {request.SlotDateTime:MMM dd, HH:mm}";

        // 1. Notify Doctor
        await _uow.Notifications.AddAsync(new Notification
        {
            UserId = doctor.UserId,
            Message = notificationMessage,
            Type = NotificationType.InApp
        }, cancellationToken);

        // 2. Notify Admins
        var admins = await _uow.Users.GetAllAsync(u => u.Role == UserRole.Admin, cancellationToken);
        foreach (var admin in admins)
        {
            await _uow.Notifications.AddAsync(new Notification
            {
                UserId = admin.Id,
                Message = notificationMessage,
                Type = NotificationType.InApp
            }, cancellationToken);
        }

        // 3. Email Patient (Confirmation - enqueued as background job)
        var patientEmail = _currentUser.Email;
        if (!string.IsNullOrEmpty(patientEmail))
        {
            _backgroundEmailService.EnqueueBookingConfirmation(patientEmail, doctor.Name, request.SlotDateTime);
        }

        await _uow.SaveChangesAsync(cancellationToken);

        return new AppointmentDto(
            patientAppointment.Id,
            doctor.Id,
            doctor.Name,
            patientAppointment.SlotDateTime,
            patientAppointment.Status,
            patientAppointment.BookingReference,
            patientAppointment.Notes,
            patientName,
            "",
            patientAppointment.CreatedAt,
            patientAppointment.IsPaid);
    }

    private static string GenerateBookingReference()
        => Guid.NewGuid().ToString("N")[..12].ToUpper();
}

// ── Public (guest) booking handler ────────────────────
public class PublicBookAppointmentCommandHandler : IRequestHandler<PublicBookAppointmentCommand, PublicAppointmentDto>
{
    private readonly IUnitOfWork _uow;
    private readonly IBackgroundEmailService _backgroundEmailService;

    public PublicBookAppointmentCommandHandler(IUnitOfWork uow, IBackgroundEmailService backgroundEmailService)
    {
        _uow = uow;
        _backgroundEmailService = backgroundEmailService;
    }

    public async Task<PublicAppointmentDto> Handle(PublicBookAppointmentCommand request, CancellationToken cancellationToken)
    {
        var doctor = await _uow.Doctors.GetByIdAsync(request.DoctorId, cancellationToken)
            ?? throw new NotFoundException(nameof(Doctor), request.DoctorId);

        if (!doctor.IsActive)
            throw new DomainException("Doctor is not active.");

        if (request.SlotDateTime < DateTime.UtcNow)
            throw new DomainException("Cannot book an appointment in the past.");

        // Check if doctor has a schedule for this day
        var schedules = await _uow.Schedules.GetAllAsync(
            s => s.DoctorId == request.DoctorId && s.DayOfWeek == request.SlotDateTime.DayOfWeek,
            cancellationToken);

        var schedule = schedules.FirstOrDefault();
        if (schedule == null)
            throw new DomainException("Doctor is not available on this day.");

        // Check if requested time falls within working hours
        var timeOfDay = request.SlotDateTime.TimeOfDay;
        if (timeOfDay < schedule.StartTime || timeOfDay >= schedule.EndTime)
            throw new DomainException("The requested slot is outside the doctor's working hours.");

        // Check for blocked slots
        var isBlocked = await _uow.BlockedSlots.GetAllAsync(
            b => b.DoctorId == request.DoctorId && request.SlotDateTime >= b.StartTime && request.SlotDateTime < b.EndTime,
            cancellationToken);

        if (isBlocked.Any())
            throw new SchedulingConflictException("This time slot is blocked.");

        // Check for existing appointments at this slot (Doctor side)
        var doctorConflict = await _uow.Appointments.GetAllAsync(
            a => a.DoctorId == request.DoctorId && a.SlotDateTime == request.SlotDateTime && a.Status != AppointmentStatus.Cancelled,
            cancellationToken);

        if (doctorConflict.Any())
            throw new SchedulingConflictException("This doctor is already booked for this slot.");

        // Check for existing appointments at this slot (Patient side - Guest)
        var patientConflict = await _uow.Appointments.GetAllAsync(
            a => (a.PatientPhone == request.PatientPhone || a.PatientEmail == request.PatientEmail) 
                && a.SlotDateTime == request.SlotDateTime && a.Status != AppointmentStatus.Cancelled,
            cancellationToken);

        if (patientConflict.Any())
            throw new SchedulingConflictException("An appointment with this phone or email already exists at this time.");

        var bookingRef = Guid.NewGuid().ToString("N")[..12].ToUpper();

        var patientAppointment = new PatientAppointment
        {
            DoctorId = request.DoctorId,
            UserId = null, // guest — no login
            SlotDateTime = request.SlotDateTime,
            Status = AppointmentStatus.Pending,
            BookingReference = bookingRef,
            Notes = request.Notes,
            PatientName = request.PatientName,
            PatientPhone = request.PatientPhone,
            PatientEmail = request.PatientEmail
        };

        await _uow.Appointments.AddAsync(patientAppointment, cancellationToken);
        try
        {
            await _uow.SaveChangesAsync(cancellationToken);
        }
        catch (SchedulingConflictException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not DomainException)
        {
            throw new SchedulingConflictException("This time slot has just been booked by another user. Please choose a different slot.", ex);
        }

        // ── Notifications ─────────────────────────────────
        var patientDispName = request.PatientName ?? "Guest";
        var notificationMessage = $"New Public Booking: {patientDispName} with Dr. {doctor.Name} on {request.SlotDateTime:MMM dd, HH:mm} (Ref: {bookingRef})";

        // 1. Notify Doctor (In-App)
        await _uow.Notifications.AddAsync(new Notification
        {
            UserId = doctor.UserId,
            Message = notificationMessage,
            Type = NotificationType.InApp
        }, cancellationToken);

        // 2. Notify Admins (In-App)
        var admins = await _uow.Users.GetAllAsync(u => u.Role == UserRole.Admin, cancellationToken);
        foreach (var admin in admins)
        {
            await _uow.Notifications.AddAsync(new Notification
            {
                UserId = admin.Id,
                Message = notificationMessage,
                Type = NotificationType.InApp
            }, cancellationToken);
        }

        // 3. Email Patient (Confirmation - enqueued as background job)
        var patientEmail = patientAppointment.PatientEmail;
        if (!string.IsNullOrEmpty(patientEmail))
        {
            _backgroundEmailService.EnqueueBookingConfirmation(patientEmail, doctor.Name, request.SlotDateTime);
        }

        await _uow.SaveChangesAsync(cancellationToken);

        return new PublicAppointmentDto(
            patientAppointment.Id,
            doctor.Id,
            bookingRef,
            doctor.Name,
            patientAppointment.SlotDateTime,
            patientAppointment.Status,
            patientAppointment.CreatedAt,
            patientAppointment.IsPaid);
    }
}

// ── Public cancel handler ─────────────────────────────
public class PublicCancelAppointmentCommandHandler : IRequestHandler<PublicCancelAppointmentCommand, Unit>
{
    private readonly IUnitOfWork _uow;

    public PublicCancelAppointmentCommandHandler(IUnitOfWork uow) => _uow = uow;

    public async Task<Unit> Handle(PublicCancelAppointmentCommand request, CancellationToken cancellationToken)
    {
        var appointments = await _uow.Appointments.GetAllAsync(
            a => a.BookingReference == request.BookingReference,
            cancellationToken);

        var appointment = appointments.FirstOrDefault()
            ?? throw new NotFoundException("Appointment", request.BookingReference);

        // Verify phone matches
        var phone = appointment.User?.PhoneNumber ?? appointment.PatientPhone;
        if (!string.Equals(phone, request.Phone, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedActionException("Phone number does not match the booking.");

        if (appointment.Status == AppointmentStatus.Cancelled)
            throw new DomainException("This appointment is already cancelled.");

        appointment.Status = AppointmentStatus.Cancelled;
        appointment.CancelledAt = DateTime.UtcNow;
        appointment.UpdatedAt = DateTime.UtcNow;

        await _uow.Appointments.UpdateAsync(appointment, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}

// ── Public reschedule handler ─────────────────────────
public class PublicRescheduleAppointmentCommandHandler : IRequestHandler<PublicRescheduleAppointmentCommand, PublicAppointmentDto>
{
    private readonly IUnitOfWork _uow;
    private readonly IBackgroundEmailService _backgroundEmailService;

    public PublicRescheduleAppointmentCommandHandler(IUnitOfWork uow, IBackgroundEmailService backgroundEmailService)
    {
        _uow = uow;
        _backgroundEmailService = backgroundEmailService;
    }

    public async Task<PublicAppointmentDto> Handle(PublicRescheduleAppointmentCommand request, CancellationToken cancellationToken)
    {
        var appointments = await _uow.Appointments.GetAllAsync(
            a => a.BookingReference == request.BookingReference,
            cancellationToken,
            a => a.Doctor);

        var appointment = appointments.FirstOrDefault()
            ?? throw new NotFoundException("Appointment", request.BookingReference);

        // Verify phone
        var phone = appointment.User?.PhoneNumber ?? appointment.PatientPhone;
        if (!string.Equals(phone, request.Phone, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedActionException("Phone number does not match the booking.");

        if (appointment.Status == AppointmentStatus.Cancelled)
            throw new DomainException("Cannot reschedule a cancelled appointment.");

        if (request.NewSlotDateTime < DateTime.UtcNow)
            throw new DomainException("Cannot reschedule an appointment to a time in the past.");

        // Check new slot availability
        var isBlocked = await _uow.BlockedSlots.GetAllAsync(
            b => b.DoctorId == appointment.DoctorId && request.NewSlotDateTime >= b.StartTime && request.NewSlotDateTime < b.EndTime,
            cancellationToken);

        if (isBlocked.Any())
            throw new SchedulingConflictException("The new time slot is blocked.");

        var existing = await _uow.Appointments.GetAllAsync(
            a => a.DoctorId == appointment.DoctorId && a.SlotDateTime == request.NewSlotDateTime
                && a.Status != AppointmentStatus.Cancelled && a.Id != appointment.Id,
            cancellationToken);

        if (existing.Any())
            throw new SchedulingConflictException("The new slot is already booked.");

        // Store old slot for logging/notification if needed
        var oldSlot = appointment.SlotDateTime;
        
        appointment.SlotDateTime = request.NewSlotDateTime;
        appointment.Status = AppointmentStatus.Rescheduled;
        appointment.UpdatedAt = DateTime.UtcNow;

        await _uow.Appointments.UpdateAsync(appointment, cancellationToken);
        try
        {
            await _uow.SaveChangesAsync(cancellationToken);
        }
        catch (SchedulingConflictException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not DomainException)
        {
            throw new SchedulingConflictException("The selected time slot is no longer available. Please choose a different slot.", ex);
        }

        // ── Notifications ─────────────────────────────────
        var notificationMessage = $"Appointment Rescheduled: Patient {appointment.PatientName ?? appointment.User?.Name} moved from {oldSlot:MMM dd, HH:mm} to {appointment.SlotDateTime:MMM dd, HH:mm} (Ref: {appointment.BookingReference})";

        // 1. Notify Doctor (In-App)
        await _uow.Notifications.AddAsync(new Notification
        {
            UserId = appointment.Doctor.UserId,
            Message = notificationMessage,
            Type = NotificationType.InApp
        }, cancellationToken);

        // 2. Notify Patient (Email - enqueued as background job)
        var patientEmail = appointment.User?.Email ?? appointment.PatientEmail;
        if (!string.IsNullOrEmpty(patientEmail))
        {
            _backgroundEmailService.EnqueueCustomEmail(
                patientEmail, 
                "Appointment Rescheduled", 
                $"<h2>Your appointment has been rescheduled</h2><p><strong>Dr. {appointment.Doctor.Name}</strong><br/>New Time: {appointment.SlotDateTime:dddd, MMMM d yyyy HH:mm}<br/>(Old Time: {oldSlot:MMM dd, HH:mm})</p>");
        }

        await _uow.SaveChangesAsync(cancellationToken);

        return new PublicAppointmentDto(
            appointment.Id,
            appointment.DoctorId,
            appointment.BookingReference,
            appointment.Doctor.Name,
            appointment.SlotDateTime,
            appointment.Status,
            appointment.CreatedAt,
            appointment.IsPaid);
    }
}

// ── Lookup by reference handler ───────────────────────
public class LookupAppointmentByReferenceQueryHandler : IRequestHandler<LookupAppointmentByReferenceQuery, PublicAppointmentDto>
{
    private readonly IUnitOfWork _uow;

    public LookupAppointmentByReferenceQueryHandler(IUnitOfWork uow) => _uow = uow;

    public async Task<PublicAppointmentDto> Handle(LookupAppointmentByReferenceQuery request, CancellationToken cancellationToken)
    {
        var hasRef = !string.IsNullOrWhiteSpace(request.BookingReference);
        var hasPhone = !string.IsNullOrWhiteSpace(request.Phone);

        if (!hasRef && !hasPhone)
            throw new DomainException("Please provide a booking reference or a phone number.");

        var appointments = await _uow.Appointments.GetAllAsync(
            a => (!hasRef || a.BookingReference == request.BookingReference) &&
                 (!hasPhone || a.PatientPhone == request.Phone || a.User.PhoneNumber == request.Phone),
            cancellationToken,
            a => a.Doctor);

        var appointment = appointments.OrderByDescending(a => a.CreatedAt).FirstOrDefault()
            ?? throw new NotFoundException("Appointment", request.BookingReference ?? request.Phone ?? "");

        return new PublicAppointmentDto(
            appointment.Id,
            appointment.DoctorId,
            appointment.BookingReference,
            appointment.Doctor.Name,
            appointment.SlotDateTime,
            appointment.Status,
            appointment.CreatedAt,
            appointment.IsPaid);
    }
}

public class SearchPublicAppointmentsQueryHandler : IRequestHandler<SearchPublicAppointmentsQuery, IEnumerable<PublicAppointmentSearchDto>>
{
    private readonly IUnitOfWork _uow;
    private readonly ITenantProvider _tenantProvider;

    public SearchPublicAppointmentsQueryHandler(IUnitOfWork uow, ITenantProvider tenantProvider)
    {
        _uow = uow;
        _tenantProvider = tenantProvider;
    }

    public async Task<IEnumerable<PublicAppointmentSearchDto>> Handle(SearchPublicAppointmentsQuery request, CancellationToken cancellationToken)
    {
        if (!_tenantProvider.TenantId.HasValue || _tenantProvider.TenantId.Value == Guid.Empty)
            throw new DomainException("Tenant identifier is required for appointment search.");

        var phone = request.Phone?.Trim();
        if (string.IsNullOrWhiteSpace(phone))
            throw new DomainException("Phone number is required for booking lookup.");

        var normalizedName = request.Name?.Trim().ToLowerInvariant();

        var appointments = await _uow.Appointments.GetAllAsync(
            a =>
                (a.PatientPhone == phone || a.User!.PhoneNumber == phone) &&
                (string.IsNullOrEmpty(normalizedName) ||
                    (a.PatientName != null && a.PatientName.ToLower().Contains(normalizedName)) ||
                    (a.User != null && a.User.Name.ToLower().Contains(normalizedName))),
            cancellationToken,
            a => a.Doctor,
            a => a.User);

        return appointments
            .OrderByDescending(a => a.CreatedAt)
            .Take(20)
            .Select(a => new PublicAppointmentSearchDto(
                a.Id,
                a.BookingReference,
                a.Doctor.Name,
                a.SlotDateTime,
                a.Status,
                a.CreatedAt,
                a.PatientName ?? a.User?.Name ?? "Patient",
                a.PatientPhone ?? a.User?.PhoneNumber ?? "",
                a.IsPaid
            ));
    }
}

// ── Authenticated handlers (existing) ─────────────────
public class UpdateAppointmentStatusCommandHandler : IRequestHandler<UpdateAppointmentStatusCommand, Unit>
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly IBackgroundEmailService _backgroundEmailService;

    public UpdateAppointmentStatusCommandHandler(IUnitOfWork uow, ICurrentUserService currentUser, IBackgroundEmailService backgroundEmailService)
    {
        _uow = uow;
        _currentUser = currentUser;
        _backgroundEmailService = backgroundEmailService;
    }

    public async Task<Unit> Handle(UpdateAppointmentStatusCommand request, CancellationToken cancellationToken)
    {
        var patientAppointment = await _uow.Appointments.GetByIdAsync(request.AppointmentId, cancellationToken)
            ?? throw new NotFoundException(nameof(PatientAppointment), request.AppointmentId);

        var currentUserId = _currentUser.UserId;
        var role = GetUserRole(_currentUser.Role);

        var isAdminOrSuperAdmin = role == UserRole.Admin || role == UserRole.SuperAdmin;
        var isReceptionist = role == UserRole.Receptionist;
        var isDoctor = role == UserRole.Doctor;
        var isClinicDeskStaff = isAdminOrSuperAdmin || isReceptionist;
        var isPatientOrUser = role == UserRole.User || role == UserRole.Patient || role == UserRole.Guest || role == null;

        // Check Doctor assignment (Doctor can only manage their own appointments)
        bool isAssignedDoctor = false;
        if (isDoctor && currentUserId.HasValue)
        {
            var doctors = await _uow.Doctors.GetAllAsync(d => d.UserId == currentUserId.Value, cancellationToken);
            var doctor = doctors.FirstOrDefault();
            if (doctor != null && doctor.Id == patientAppointment.DoctorId)
            {
                isAssignedDoctor = true;
            }
        }

        var isOwner = currentUserId.HasValue && patientAppointment.UserId == currentUserId.Value;

        // 0. Base authorization check: must be clinic desk staff, assigned doctor, or the owning patient
        if (!isClinicDeskStaff && !isAssignedDoctor && !isOwner)
        {
            throw new UnauthorizedActionException("You are not authorized to modify this appointment.");
        }

        // 1. Payment status check (IsPaid)
        // If caller is NOT clinic desk staff AND NOT the assigned doctor:
        // Patients / regular users cannot modify IsPaid.
        // If request.IsPaid has value and differs from current appointment IsPaid -> Reject with 403.
        if (!isClinicDeskStaff && !isAssignedDoctor)
        {
            if (request.IsPaid.HasValue && request.IsPaid.Value != patientAppointment.IsPaid)
            {
                throw new UnauthorizedActionException("Only authorized clinic staff can modify appointment payment status.");
            }
        }
        else
        {
            // Staff / assigned doctor can update payment status if provided
            if (request.IsPaid.HasValue)
            {
                patientAppointment.IsPaid = request.IsPaid.Value;
            }
        }

        // 2. Status transition check (Closed Whitelist State Machine)
        if (request.NewStatus.HasValue && request.NewStatus.Value != patientAppointment.Status)
        {
            var newStatus = request.NewStatus.Value;

            if (isPatientOrUser && !isClinicDeskStaff && !isAssignedDoctor)
            {
                // Patient role: CAN ONLY CANCEL their own pending, confirmed, or rescheduled appointment
                if (newStatus != AppointmentStatus.Cancelled)
                {
                    throw new UnauthorizedActionException("Patients are only permitted to cancel their appointments.");
                }

                if (patientAppointment.Status != AppointmentStatus.Pending &&
                    patientAppointment.Status != AppointmentStatus.Confirmed &&
                    patientAppointment.Status != AppointmentStatus.Rescheduled)
                {
                    throw new InvalidStatusTransitionException(patientAppointment.Status.ToString(), newStatus.ToString());
                }
            }
            else
            {
                // Staff / Doctor closed whitelist transition matrix
                bool isValidTransition = (patientAppointment.Status, newStatus) switch
                {
                    (AppointmentStatus.Pending, AppointmentStatus.Confirmed) => true,
                    (AppointmentStatus.Pending, AppointmentStatus.Cancelled) => true,
                    (AppointmentStatus.Pending, AppointmentStatus.Rescheduled) => true,
                    (AppointmentStatus.Confirmed, AppointmentStatus.Completed) => true,
                    (AppointmentStatus.Confirmed, AppointmentStatus.Cancelled) => true,
                    (AppointmentStatus.Confirmed, AppointmentStatus.NoShow) => true,
                    (AppointmentStatus.Confirmed, AppointmentStatus.Rescheduled) => true,
                    (AppointmentStatus.Rescheduled, AppointmentStatus.Confirmed) => true,
                    (AppointmentStatus.Rescheduled, AppointmentStatus.Cancelled) => true,
                    (AppointmentStatus.NoShow, AppointmentStatus.Cancelled) => true,
                    _ => false
                };

                if (!isValidTransition)
                {
                    throw new InvalidStatusTransitionException(patientAppointment.Status.ToString(), newStatus.ToString());
                }
            }

            patientAppointment.Status = newStatus;
            if (newStatus == AppointmentStatus.Confirmed)
                patientAppointment.ConfirmedAt = DateTime.UtcNow;
            if (newStatus == AppointmentStatus.Cancelled)
                patientAppointment.CancelledAt = DateTime.UtcNow;
        }

        patientAppointment.UpdatedAt = DateTime.UtcNow;
        await _uow.Appointments.UpdateAsync(patientAppointment, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        // Notify patient if completed (enqueued as background job)
        if (request.NewStatus == AppointmentStatus.Completed)
        {
            var email = patientAppointment.User?.Email ?? patientAppointment.PatientEmail;
            if (!string.IsNullOrEmpty(email))
            {
                var doctor = await _uow.Doctors.GetByIdAsync(patientAppointment.DoctorId, cancellationToken);
                _backgroundEmailService.EnqueueCustomEmail(email, "Your appointment is completed", 
                    $"<h2>Thank you!</h2><p>Your appointment with Dr. {doctor?.Name ?? "Doctor"} on {patientAppointment.SlotDateTime:MMM dd, yyyy} is now marked as completed.</p>");
            }
        }

        return Unit.Value;
    }

    private static UserRole? GetUserRole(string? roleStr)
    {
        if (string.IsNullOrWhiteSpace(roleStr)) return null;
        if (Enum.TryParse<UserRole>(roleStr, true, out var roleEnum)) return roleEnum;
        if (int.TryParse(roleStr, out var intVal) && Enum.IsDefined(typeof(UserRole), intVal)) return (UserRole)intVal;
        return null;
    }
}

public class CancelAppointmentCommandHandler : IRequestHandler<CancelAppointmentCommand, Unit>
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;

    public CancelAppointmentCommandHandler(IUnitOfWork uow, ICurrentUserService currentUser)
    {
        _uow = uow;
        _currentUser = currentUser;
    }

    public async Task<Unit> Handle(CancelAppointmentCommand request, CancellationToken cancellationToken)
    {
        var patientAppointment = await _uow.Appointments.GetByIdAsync(request.AppointmentId, cancellationToken)
            ?? throw new NotFoundException(nameof(PatientAppointment), request.AppointmentId);

        var currentUserId = _currentUser.UserId;
        var role = GetUserRole(_currentUser.Role);

        var isClinicDeskStaff = role == UserRole.Admin || role == UserRole.SuperAdmin || role == UserRole.Receptionist;
        
        bool isAssignedDoctor = false;
        if (role == UserRole.Doctor && currentUserId.HasValue)
        {
            var doctors = await _uow.Doctors.GetAllAsync(d => d.UserId == currentUserId.Value, cancellationToken);
            var doctor = doctors.FirstOrDefault();
            if (doctor != null && doctor.Id == patientAppointment.DoctorId)
            {
                isAssignedDoctor = true;
            }
        }

        var isOwner = currentUserId.HasValue && patientAppointment.UserId == currentUserId.Value;

        if (!isClinicDeskStaff && !isAssignedDoctor && !isOwner)
            throw new UnauthorizedActionException("You are not authorized to cancel this appointment.");

        if (patientAppointment.Status == AppointmentStatus.Cancelled)
            throw new DomainException("This appointment is already cancelled.");

        if (patientAppointment.Status == AppointmentStatus.Completed)
            throw new DomainException("Completed appointments cannot be cancelled.");

        patientAppointment.Status = AppointmentStatus.Cancelled;
        patientAppointment.CancelledAt = DateTime.UtcNow;
        patientAppointment.UpdatedAt = DateTime.UtcNow;

        await _uow.Appointments.UpdateAsync(patientAppointment, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }

    private static UserRole? GetUserRole(string? roleStr)
    {
        if (string.IsNullOrWhiteSpace(roleStr)) return null;
        if (Enum.TryParse<UserRole>(roleStr, true, out var roleEnum)) return roleEnum;
        if (int.TryParse(roleStr, out var intVal) && Enum.IsDefined(typeof(UserRole), intVal)) return (UserRole)intVal;
        return null;
    }
}

public class GetMyAppointmentsQueryHandler : IRequestHandler<GetMyAppointmentsQuery, IEnumerable<AppointmentDto>>
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;

    public GetMyAppointmentsQueryHandler(IUnitOfWork uow, ICurrentUserService currentUser)
    {
        _uow = uow;
        _currentUser = currentUser;
    }

    public async Task<IEnumerable<AppointmentDto>> Handle(GetMyAppointmentsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId!.Value;
        var Appointments = await _uow.Appointments.GetAllAsync(
            a => a.UserId == userId && (!request.Status.HasValue || a.Status == request.Status),
            cancellationToken,
            a => a.Doctor);

        return Appointments
            .Select(a => new AppointmentDto(
                a.Id,
                a.DoctorId,
                a.Doctor.Name,
                a.SlotDateTime,
                a.Status,
                a.BookingReference,
                a.Notes,
                a.User?.Name ?? a.PatientName ?? "System User",
                a.User?.PhoneNumber ?? a.PatientPhone ?? "No Phone",
                a.CreatedAt,
                a.IsPaid
            ));
    }
}
