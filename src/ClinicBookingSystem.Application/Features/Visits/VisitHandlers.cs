using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Exceptions;
using ClinicBookingSystem.Domain.Interfaces;
using MediatR;

namespace ClinicBookingSystem.Application.Features.Visits;

public class VisitHandlers : 
    IRequestHandler<CreateVisitCommand, VisitSummaryDto>,
    IRequestHandler<CreateComprehensiveVisitCommand, VisitDetailDto>,
    IRequestHandler<UpdateComprehensiveVisitCommand, VisitDetailDto>,
    IRequestHandler<DeleteVisitCommand, Unit>,
    IRequestHandler<AddVitalsCommand, Unit>,
    IRequestHandler<AddPrescriptionCommand, Unit>,
    IRequestHandler<AddDiagnosisCommand, Unit>,
    IRequestHandler<UploadVisitImageCommand, string>,
    IRequestHandler<GetVisitByIdQuery, VisitDetailDto>,
    IRequestHandler<GetVisitsByPatientQuery, IEnumerable<VisitSummaryDto>>,
    IRequestHandler<GetVisitFileQuery, (Stream Stream, string ContentType, string FileName)>
{
    private readonly IUnitOfWork _uow;
    private readonly IFileService _fileService;
    private readonly ICurrentUserService _currentUser;

    public VisitHandlers(IUnitOfWork uow, IFileService fileService, ICurrentUserService currentUser)
    {
        _uow = uow;
        _fileService = fileService;
        _currentUser = currentUser;
    }

    private bool IsAdminOrSuperAdmin =>
        _currentUser.Role == "SuperAdmin" || _currentUser.Role == "Admin"
        || _currentUser.Role == "6" || _currentUser.Role == "2";

    private bool IsStaff =>
        IsAdminOrSuperAdmin || _currentUser.Role == "Receptionist" || _currentUser.Role == "3";

    private bool IsDoctor =>
        _currentUser.Role == "Doctor" || _currentUser.Role == "4";

    private bool IsDoctorOrStaff =>
        IsStaff || IsDoctor;

    private async Task<bool> IsAssignedDoctorAsync(Guid doctorId, Guid currentUserId, CancellationToken ct)
    {
        if (!IsDoctor && !IsAdminOrSuperAdmin) return false;
        if (IsAdminOrSuperAdmin) return true;

        var doctor = await _uow.Doctors.GetByIdAsync(doctorId, ct);
        if (doctor != null && doctor.UserId == currentUserId) return true;

        var doctors = await _uow.Doctors.GetAllAsync(d => d.UserId == currentUserId, ct);
        return doctors.Any(d => d.Id == doctorId);
    }

    private async Task<bool> IsOwningPatientAsync(Guid patientId, Guid currentUserId, CancellationToken ct)
    {
        if (patientId == currentUserId) return true;

        var patient = await _uow.Patients.GetByIdAsync(patientId, ct);
        if (patient != null && patient.UserId.HasValue && patient.UserId.Value == currentUserId)
            return true;

        return false;
    }

    public async Task<VisitSummaryDto> Handle(CreateVisitCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
            throw new UnauthorizedActionException("Authentication required.");

        if (!IsDoctorOrStaff)
            throw new UnauthorizedActionException("Only clinical staff can create visit records.");

        var visit = new Visit
        {
            PatientId = request.PatientId,
            DoctorId = request.DoctorId,
            VisitType = request.VisitType,
            VisitDate = request.VisitDate,
            Symptoms = request.Symptoms,
            Notes = request.Notes
        };

        await _uow.Visits.AddAsync(visit, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        return new VisitSummaryDto(visit.Id, visit.PatientId, visit.DoctorId, visit.VisitType, visit.VisitDate, visit.Symptoms, visit.Notes);
    }

    public async Task<VisitDetailDto> Handle(CreateComprehensiveVisitCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
            throw new UnauthorizedActionException("Authentication required.");

        if (!IsDoctor && !IsAdminOrSuperAdmin)
            throw new UnauthorizedActionException("Only doctors or administrators can create comprehensive clinical visit records.");

        if (IsDoctor && !await IsAssignedDoctorAsync(request.DoctorId, _currentUser.UserId.Value, cancellationToken))
            throw new UnauthorizedActionException("Doctors can only create clinical records for themselves.");

        var visit = new Visit
        {
            PatientId = request.PatientId,
            DoctorId = request.DoctorId,
            VisitType = request.VisitType,
            VisitDate = request.VisitDate,
            Symptoms = request.Symptoms,
            Notes = request.Notes
        };
        await _uow.Visits.AddAsync(visit, cancellationToken);
        
        if (request.Vitals != null) {
            await _uow.Vitals.AddAsync(new Vitals {
                Visit = visit,
                BloodPressure = request.Vitals.BloodPressure,
                HeartRate = request.Vitals.HeartRate,
                Temperature = request.Vitals.Temperature,
                Weight = request.Vitals.Weight,
                Height = request.Vitals.Height,
                PO2 = request.Vitals.PO2,
                RBS = request.Vitals.RBS,
                BMI = request.Vitals.BMI
            }, cancellationToken);
        }
        
        if (request.Examination != null) {
            await _uow.Examinations.AddAsync(new Examination {
                Visit = visit,
                GeneralExamination = request.Examination.GeneralExamination,
                LocalExamination = request.Examination.LocalExamination,
                PhysicalNotes = request.Examination.PhysicalNotes,

                // Respiratory
                Resp_Inspection = request.Examination.Resp_Inspection,
                Resp_Palpation = request.Examination.Resp_Palpation,
                Resp_Percussion = request.Examination.Resp_Percussion,
                Resp_Auscultation = request.Examination.Resp_Auscultation,

                // Cardiovascular
                Cvs_Pulse = request.Examination.Cvs_Pulse,
                Cvs_HeartSounds = request.Examination.Cvs_HeartSounds,
                Cvs_Murmurs = request.Examination.Cvs_Murmurs,
                Cvs_Edema = request.Examination.Cvs_Edema,

                // Nervous
                Cns_Consciousness = request.Examination.Cns_Consciousness,
                Cns_MotorPower = request.Examination.Cns_MotorPower,
                Cns_Sensation = request.Examination.Cns_Sensation,
                Cns_Reflexes = request.Examination.Cns_Reflexes,

                // Gastrointestinal
                Git_Inspection = request.Examination.Git_Inspection,
                Git_Palpation = request.Examination.Git_Palpation,
                Git_Percussion = request.Examination.Git_Percussion,
                Git_Auscultation = request.Examination.Git_Auscultation,

                // Musculoskeletal
                Msk_Swelling = request.Examination.Msk_Swelling,
                Msk_Tenderness = request.Examination.Msk_Tenderness,
                Msk_Rom = request.Examination.Msk_Rom,
                Msk_Deformity = request.Examination.Msk_Deformity,

                // Skin
                Skin_Rash = request.Examination.Skin_Rash,
                Skin_Ulcers = request.Examination.Skin_Ulcers,
                Skin_Pigmentation = request.Examination.Skin_Pigmentation,
                Skin_Infection = request.Examination.Skin_Infection
            }, cancellationToken);
        }

        if (request.Diagnoses != null && request.Diagnoses.Any()) {
            foreach (var d in request.Diagnoses) {
                await _uow.Diagnoses.AddAsync(new Diagnosis { Visit = visit, ICD10Code = d.ICD10Code, Description = d.Description }, cancellationToken);
            }
        }

        if (request.Prescriptions != null && request.Prescriptions.Any()) {
            foreach (var p in request.Prescriptions) {
                await _uow.Prescriptions.AddAsync(new Prescription { Visit = visit, MedicationName = p.MedicationName, Dosage = p.Dosage, Instructions = p.Instructions, Duration = p.Duration }, cancellationToken);
            }
        }
        
        if (request.LabOrders != null && request.LabOrders.Any()) {
            foreach (var l in request.LabOrders) {
                await _uow.LabOrders.AddAsync(new LabOrder { Visit = visit, TestName = l.TestName, OrderDate = l.OrderDate ?? DateTime.UtcNow }, cancellationToken);
            }
        }

        if (request.ImagingOrders != null && request.ImagingOrders.Any()) {
            foreach (var i in request.ImagingOrders) {
                await _uow.ImagingOrders.AddAsync(new ImagingOrder { Visit = visit, ImagingType = i.ImagingType, BodyPart = i.BodyPart, ImageData = i.ImageData, ImageUrl = i.ImageUrl, OrderDate = i.OrderDate ?? DateTime.UtcNow }, cancellationToken);
            }
        }

        if (request.Results != null && request.Results.Any()) {
            foreach (var r in request.Results) {
                await _uow.Results.AddAsync(new Result { Visit = visit, LabResult = r.LabResult, ImagingResult = r.ImagingResult, OtherResult = r.OtherResult, ImageData = r.ImageData, ImageUrl = r.ImageUrl, ResultDate = r.ResultDate ?? DateTime.UtcNow }, cancellationToken);
            }
        }

        await _uow.SaveChangesAsync(cancellationToken);
        
        return await Handle(new GetVisitByIdQuery(visit.Id), cancellationToken);
    }

    public async Task<VisitDetailDto> Handle(UpdateComprehensiveVisitCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
            throw new UnauthorizedActionException("Authentication required.");

        var visit = await _uow.Visits.GetByIdAsync(request.Id, cancellationToken,
            v => v.Vitals,
            v => v.Examination,
            v => v.Diagnoses,
            v => v.Prescriptions,
            v => v.LabOrders,
            v => v.ImagingOrders,
            v => v.Results,
            v => v.Doctor);

        if (visit == null)
            throw new NotFoundException(nameof(Visit), request.Id);

        if (!IsAdminOrSuperAdmin)
        {
            if (!IsDoctor || !await IsAssignedDoctorAsync(visit.DoctorId, _currentUser.UserId.Value, cancellationToken))
                throw new UnauthorizedActionException("You are not authorized to modify this clinical visit.");
        }

        visit.VisitType = request.VisitType;
        visit.VisitDate = request.VisitDate;
        visit.Symptoms = request.Symptoms;
        visit.Notes = request.Notes;

        // Map Vitals
        if (request.Vitals == null && visit.Vitals != null) {
            await _uow.Vitals.DeleteAsync(visit.Vitals, cancellationToken);
            visit.Vitals = null;
        } else if (request.Vitals != null) {
            if (visit.Vitals == null) {
                visit.Vitals = new Vitals { VisitId = visit.Id };
                await _uow.Vitals.AddAsync(visit.Vitals, cancellationToken);
            }
            visit.Vitals.BloodPressure = request.Vitals.BloodPressure;
            visit.Vitals.HeartRate = request.Vitals.HeartRate;
            visit.Vitals.Temperature = request.Vitals.Temperature;
            visit.Vitals.Weight = request.Vitals.Weight;
            visit.Vitals.Height = request.Vitals.Height;
            visit.Vitals.PO2 = request.Vitals.PO2;
            visit.Vitals.RBS = request.Vitals.RBS;
            visit.Vitals.BMI = request.Vitals.BMI;
        }

        // Map Examination
        if (request.Examination == null && visit.Examination != null) {
            await _uow.Examinations.DeleteAsync(visit.Examination, cancellationToken);
            visit.Examination = null;
        } else if (request.Examination != null) {
            if (visit.Examination == null) {
                visit.Examination = new Examination { VisitId = visit.Id };
                await _uow.Examinations.AddAsync(visit.Examination, cancellationToken);
            }
            visit.Examination.GeneralExamination = request.Examination.GeneralExamination;
            visit.Examination.LocalExamination = request.Examination.LocalExamination;
            visit.Examination.PhysicalNotes = request.Examination.PhysicalNotes;

            // Respiratory
            visit.Examination.Resp_Inspection = request.Examination.Resp_Inspection;
            visit.Examination.Resp_Palpation = request.Examination.Resp_Palpation;
            visit.Examination.Resp_Percussion = request.Examination.Resp_Percussion;
            visit.Examination.Resp_Auscultation = request.Examination.Resp_Auscultation;

            // Cardiovascular
            visit.Examination.Cvs_Pulse = request.Examination.Cvs_Pulse;
            visit.Examination.Cvs_HeartSounds = request.Examination.Cvs_HeartSounds;
            visit.Examination.Cvs_Murmurs = request.Examination.Cvs_Murmurs;
            visit.Examination.Cvs_Edema = request.Examination.Cvs_Edema;

            // Nervous
            visit.Examination.Cns_Consciousness = request.Examination.Cns_Consciousness;
            visit.Examination.Cns_MotorPower = request.Examination.Cns_MotorPower;
            visit.Examination.Cns_Sensation = request.Examination.Cns_Sensation;
            visit.Examination.Cns_Reflexes = request.Examination.Cns_Reflexes;

            // Gastrointestinal
            visit.Examination.Git_Inspection = request.Examination.Git_Inspection;
            visit.Examination.Git_Palpation = request.Examination.Git_Palpation;
            visit.Examination.Git_Percussion = request.Examination.Git_Percussion;
            visit.Examination.Git_Auscultation = request.Examination.Git_Auscultation;

            // Musculoskeletal
            visit.Examination.Msk_Swelling = request.Examination.Msk_Swelling;
            visit.Examination.Msk_Tenderness = request.Examination.Msk_Tenderness;
            visit.Examination.Msk_Rom = request.Examination.Msk_Rom;
            visit.Examination.Msk_Deformity = request.Examination.Msk_Deformity;

            // Skin
            visit.Examination.Skin_Rash = request.Examination.Skin_Rash;
            visit.Examination.Skin_Ulcers = request.Examination.Skin_Ulcers;
            visit.Examination.Skin_Pigmentation = request.Examination.Skin_Pigmentation;
            visit.Examination.Skin_Infection = request.Examination.Skin_Infection;
        }

        // Map Diagnoses (Replace all)
        if (visit.Diagnoses != null && visit.Diagnoses.Any()) {
            foreach (var d in visit.Diagnoses.ToList()) await _uow.Diagnoses.DeleteAsync(d, cancellationToken);
        }
        if (request.Diagnoses != null) {
            foreach (var d in request.Diagnoses) {
                await _uow.Diagnoses.AddAsync(new Diagnosis { VisitId = visit.Id, ICD10Code = d.ICD10Code, Description = d.Description }, cancellationToken);
            }
        }

        // Map Prescriptions (Replace all)
        if (visit.Prescriptions != null && visit.Prescriptions.Any()) {
            foreach (var p in visit.Prescriptions.ToList()) await _uow.Prescriptions.DeleteAsync(p, cancellationToken);
        }
        if (request.Prescriptions != null) {
            foreach (var p in request.Prescriptions) {
                await _uow.Prescriptions.AddAsync(new Prescription { VisitId = visit.Id, MedicationName = p.MedicationName, Dosage = p.Dosage, Instructions = p.Instructions, Duration = p.Duration }, cancellationToken);
            }
        }

        // Map LabOrders
        if (visit.LabOrders != null && visit.LabOrders.Any()) {
            foreach (var l in visit.LabOrders.ToList()) await _uow.LabOrders.DeleteAsync(l, cancellationToken);
        }
        if (request.LabOrders != null) {
            foreach (var l in request.LabOrders) {
                await _uow.LabOrders.AddAsync(new LabOrder { VisitId = visit.Id, TestName = l.TestName, OrderDate = l.OrderDate ?? DateTime.UtcNow }, cancellationToken);
            }
        }

        // Map ImagingOrders
        if (visit.ImagingOrders != null && visit.ImagingOrders.Any()) {
            foreach (var i in visit.ImagingOrders.ToList()) await _uow.ImagingOrders.DeleteAsync(i, cancellationToken);
        }
        if (request.ImagingOrders != null) {
            foreach (var i in request.ImagingOrders) {
                await _uow.ImagingOrders.AddAsync(new ImagingOrder { VisitId = visit.Id, ImagingType = i.ImagingType, BodyPart = i.BodyPart, ImageData = i.ImageData, ImageUrl = i.ImageUrl, OrderDate = i.OrderDate ?? DateTime.UtcNow }, cancellationToken);
            }
        }

        // Map Results
        if (visit.Results != null && visit.Results.Any()) {
            foreach (var r in visit.Results.ToList()) await _uow.Results.DeleteAsync(r, cancellationToken);
        }
        if (request.Results != null) {
            foreach (var r in request.Results) {
                await _uow.Results.AddAsync(new Result { VisitId = visit.Id, LabResult = r.LabResult, ImagingResult = r.ImagingResult, OtherResult = r.OtherResult, ImageData = r.ImageData, ImageUrl = r.ImageUrl, ResultDate = r.ResultDate ?? DateTime.UtcNow }, cancellationToken);
            }
        }

        await _uow.SaveChangesAsync(cancellationToken);
        
        return await Handle(new GetVisitByIdQuery(visit.Id), cancellationToken);
    }

    public async Task<Unit> Handle(DeleteVisitCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
            throw new UnauthorizedActionException("Authentication required.");

        var visit = await _uow.Visits.GetByIdAsync(request.Id, cancellationToken, v => v.Doctor)
            ?? throw new NotFoundException(nameof(Visit), request.Id);

        if (!IsAdminOrSuperAdmin)
        {
            if (!IsDoctor || !await IsAssignedDoctorAsync(visit.DoctorId, _currentUser.UserId.Value, cancellationToken))
                throw new UnauthorizedActionException("Only administrators or the assigned doctor can delete a visit record.");
        }

        await _uow.Visits.DeleteAsync(visit, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }

    public async Task<Unit> Handle(AddVitalsCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
            throw new UnauthorizedActionException("Authentication required.");

        if (!IsDoctorOrStaff)
            throw new UnauthorizedActionException("Only clinical staff can record patient vitals.");

        var visit = await _uow.Visits.GetByIdAsync(request.VisitId, cancellationToken)
            ?? throw new NotFoundException(nameof(Visit), request.VisitId);

        var vitals = new Vitals
        {
            VisitId = request.VisitId,
            BloodPressure = request.BloodPressure,
            HeartRate = request.HeartRate,
            Temperature = request.Temperature,
            Weight = request.Weight,
            Height = request.Height,
            PO2 = request.PO2,
            RBS = request.RBS
        };
        await _uow.Vitals.AddAsync(vitals, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }

    public async Task<Unit> Handle(AddPrescriptionCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
            throw new UnauthorizedActionException("Authentication required.");

        var visit = await _uow.Visits.GetByIdAsync(request.VisitId, cancellationToken, v => v.Doctor)
            ?? throw new NotFoundException(nameof(Visit), request.VisitId);

        if (!IsAdminOrSuperAdmin)
        {
            if (!IsDoctor || !await IsAssignedDoctorAsync(visit.DoctorId, _currentUser.UserId.Value, cancellationToken))
                throw new UnauthorizedActionException("Only doctors can prescribe medications.");
        }

        var prescription = new Prescription
        {
            VisitId = request.VisitId,
            MedicationName = request.MedicationName,
            Dosage = request.Dosage,
            Instructions = request.Instructions,
            Duration = request.Duration
        };
        await _uow.Prescriptions.AddAsync(prescription, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }

    public async Task<Unit> Handle(AddDiagnosisCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
            throw new UnauthorizedActionException("Authentication required.");

        var visit = await _uow.Visits.GetByIdAsync(request.VisitId, cancellationToken, v => v.Doctor)
            ?? throw new NotFoundException(nameof(Visit), request.VisitId);

        if (!IsAdminOrSuperAdmin)
        {
            if (!IsDoctor || !await IsAssignedDoctorAsync(visit.DoctorId, _currentUser.UserId.Value, cancellationToken))
                throw new UnauthorizedActionException("Only doctors can record medical diagnoses.");
        }

        var diagnosis = new Diagnosis
        {
            VisitId = request.VisitId,
            ICD10Code = request.ICD10Code,
            Description = request.Description
        };
        await _uow.Diagnoses.AddAsync(diagnosis, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }

    public async Task<VisitDetailDto> Handle(GetVisitByIdQuery request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
            throw new UnauthorizedActionException("Authentication required.");

        var currentUserId = _currentUser.UserId.Value;

        var visit = await _uow.Visits.GetByIdAsync(
            request.Id,
            cancellationToken,
            v => v.Vitals,
            v => v.Examination,
            v => v.Diagnoses,
            v => v.Prescriptions,
            v => v.LabOrders,
            v => v.ImagingOrders,
            v => v.Results,
            v => v.Doctor,
            v => v.Patient);

        if (visit == null)
            throw new NotFoundException(nameof(Visit), request.Id);

        if (!IsStaff)
        {
            bool isDoctor = (visit.Doctor != null && visit.Doctor.UserId == currentUserId)
                            || await IsAssignedDoctorAsync(visit.DoctorId, currentUserId, cancellationToken);

            bool isPatient = (visit.PatientId == currentUserId)
                             || (visit.Patient != null && visit.Patient.UserId == currentUserId)
                             || await IsOwningPatientAsync(visit.PatientId, currentUserId, cancellationToken);

            if (!isDoctor && !isPatient)
            {
                throw new UnauthorizedActionException("You do not have permission to access this medical record.");
            }
        }

        return new VisitDetailDto(
            visit.Id,
            visit.PatientId,
            visit.DoctorId,
            visit.VisitType,
            visit.VisitDate,
            visit.Symptoms,
            visit.Notes,
            visit.Vitals != null ? new VitalsDto {
                BloodPressure = visit.Vitals.BloodPressure,
                HeartRate = visit.Vitals.HeartRate,
                Temperature = visit.Vitals.Temperature,
                Weight = visit.Vitals.Weight,
                Height = visit.Vitals.Height,
                PO2 = visit.Vitals.PO2,
                RBS = visit.Vitals.RBS,
                BMI = visit.Vitals.BMI
            } : null,
            visit.Examination != null ? new ExaminationDto {
                GeneralExamination = visit.Examination.GeneralExamination,
                LocalExamination = visit.Examination.LocalExamination,
                PhysicalNotes = visit.Examination.PhysicalNotes,
                Resp_Inspection = visit.Examination.Resp_Inspection,
                Resp_Palpation = visit.Examination.Resp_Palpation,
                Resp_Percussion = visit.Examination.Resp_Percussion,
                Resp_Auscultation = visit.Examination.Resp_Auscultation,
                Cvs_Pulse = visit.Examination.Cvs_Pulse,
                Cvs_HeartSounds = visit.Examination.Cvs_HeartSounds,
                Cvs_Murmurs = visit.Examination.Cvs_Murmurs,
                Cvs_Edema = visit.Examination.Cvs_Edema,
                Cns_Consciousness = visit.Examination.Cns_Consciousness,
                Cns_MotorPower = visit.Examination.Cns_MotorPower,
                Cns_Sensation = visit.Examination.Cns_Sensation,
                Cns_Reflexes = visit.Examination.Cns_Reflexes,
                Git_Inspection = visit.Examination.Git_Inspection,
                Git_Palpation = visit.Examination.Git_Palpation,
                Git_Percussion = visit.Examination.Git_Percussion,
                Git_Auscultation = visit.Examination.Git_Auscultation,
                Msk_Swelling = visit.Examination.Msk_Swelling,
                Msk_Tenderness = visit.Examination.Msk_Tenderness,
                Msk_Rom = visit.Examination.Msk_Rom,
                Msk_Deformity = visit.Examination.Msk_Deformity,
                Skin_Rash = visit.Examination.Skin_Rash,
                Skin_Ulcers = visit.Examination.Skin_Ulcers,
                Skin_Pigmentation = visit.Examination.Skin_Pigmentation,
                Skin_Infection = visit.Examination.Skin_Infection
            } : null,
            visit.Diagnoses.Select(d => new DiagnosisDto(d.Id, d.ICD10Code, d.Description)).ToList(),
            visit.Prescriptions.Select(p => new PrescriptionDto(p.Id, p.MedicationName, p.Dosage, p.Instructions, p.Duration)).ToList(),
            visit.LabOrders.Select(l => new LabOrderDto(l.Id, l.TestName, l.OrderDate)).ToList(),
            visit.ImagingOrders.Select(i => new ImagingOrderDto(i.Id, i.ImagingType, i.BodyPart, i.ImageData, i.ImageUrl, i.OrderDate)).ToList(),
            visit.Results.Select(r => new ResultDto(r.Id, r.LabResult, r.ImagingResult, r.OtherResult, r.ImageData, r.ImageUrl, r.ResultDate)).ToList()
        );
    }

    public async Task<IEnumerable<VisitSummaryDto>> Handle(GetVisitsByPatientQuery request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
            throw new UnauthorizedActionException("Authentication required.");

        var currentUserId = _currentUser.UserId.Value;

        if (!IsDoctorOrStaff)
        {
            bool isOwningPatient = await IsOwningPatientAsync(request.PatientId, currentUserId, cancellationToken);
            if (!isOwningPatient)
            {
                throw new UnauthorizedActionException("You can only view your own visit history.");
            }
        }

        var visits = await _uow.Visits.GetAllAsync(
            v => v.PatientId == request.PatientId,
            cancellationToken,
            v => v.Diagnoses,
            v => v.Prescriptions,
            v => v.ImagingOrders);

        return visits.Select(v => new VisitSummaryDto(
            v.Id,
            v.PatientId,
            v.DoctorId,
            v.VisitType,
            v.VisitDate,
            v.Symptoms,
            v.Notes,
            v.Diagnoses.Select(d => new DiagnosisDto(d.Id, d.ICD10Code, d.Description)).ToList(),
            v.Prescriptions.Select(p => new PrescriptionDto(p.Id, p.MedicationName, p.Dosage, p.Instructions, p.Duration)).ToList(),
            v.ImagingOrders.Select(i => new ImagingOrderDto(i.Id, i.ImagingType, i.BodyPart, i.ImageData, i.ImageUrl, i.OrderDate)).ToList()
        ));
    }

    public async Task<string> Handle(UploadVisitImageCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
            throw new UnauthorizedActionException("Authentication required.");

        if (!IsDoctorOrStaff)
            throw new UnauthorizedActionException("Only clinical staff can upload medical files.");

        var fileId = await _fileService.SaveMedicalFileAsync(request.FileStream, request.FileName, cancellationToken);
        return $"/api/Visits/files/{fileId}";
    }

    public async Task<(Stream Stream, string ContentType, string FileName)> Handle(GetVisitFileQuery request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId == null)
            throw new UnauthorizedActionException("Authentication required to access medical attachments.");

        var currentUserId = _currentUser.UserId.Value;
        var targetFileId = Path.GetFileName(request.FileId.TrimStart('/', '\\'));

        // Lookup visit attachment across ImagingOrders and Results
        var imagingOrders = await _uow.ImagingOrders.GetAllAsync(
            i => i.ImageUrl != null && (i.ImageUrl.EndsWith(targetFileId) || i.ImageUrl.Contains(targetFileId)),
            cancellationToken,
            i => i.Visit);

        var imaging = imagingOrders.FirstOrDefault();
        Guid? visitId = imaging?.VisitId ?? imaging?.Visit?.Id;

        if (!visitId.HasValue)
        {
            var results = await _uow.Results.GetAllAsync(
                r => r.ImageUrl != null && (r.ImageUrl.EndsWith(targetFileId) || r.ImageUrl.Contains(targetFileId)),
                cancellationToken,
                r => r.Visit);

            var result = results.FirstOrDefault();
            visitId = result?.VisitId ?? result?.Visit?.Id;
        }

        if (visitId.HasValue)
        {
            var visit = await _uow.Visits.GetByIdAsync(
                visitId.Value,
                cancellationToken,
                v => v.Doctor,
                v => v.Patient);

            if (visit != null)
            {
                if (!IsStaff)
                {
                    bool isDoctor = (visit.Doctor != null && visit.Doctor.UserId == currentUserId)
                                    || await IsAssignedDoctorAsync(visit.DoctorId, currentUserId, cancellationToken);

                    bool isPatient = (visit.PatientId == currentUserId)
                                     || (visit.Patient != null && visit.Patient.UserId == currentUserId)
                                     || await IsOwningPatientAsync(visit.PatientId, currentUserId, cancellationToken);

                    if (!isDoctor && !isPatient)
                    {
                        throw new UnauthorizedActionException("You do not have permission to access this medical attachment.");
                    }
                }
            }
        }
        else
        {
            if (!IsDoctorOrStaff)
            {
                throw new UnauthorizedActionException("Medical file is not linked or caller is not authorized.");
            }
        }

        return await _fileService.GetMedicalFileAsync(targetFileId, cancellationToken);
    }
}
