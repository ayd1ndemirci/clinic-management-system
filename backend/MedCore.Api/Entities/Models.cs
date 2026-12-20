using Microsoft.AspNetCore.Identity;

namespace MedCore.Api.Entities;

public class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public Staff? Staff { get; set; }
}

public class Department
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
}

public class Staff
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public string JobTitle { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public Doctor? Doctor { get; set; }
}

public class Doctor
{
    public Guid Id { get; set; }
    public Guid StaffId { get; set; }
    public Staff Staff { get; set; } = null!;
    public Guid DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    public string Specialty { get; set; } = "";
    public int AppointmentMinutes { get; set; } = 30;
    public List<DoctorWorkingHours> WorkingHours { get; set; } = [];
}

public class DoctorWorkingHours
{
    public Guid Id { get; set; }
    public Guid DoctorId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartsAt { get; set; }
    public TimeOnly EndsAt { get; set; }
}

public class Patient
{
    public Guid Id { get; set; }
    public long PatientNumber { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public DateOnly DateOfBirth { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? EmergencyContact { get; set; }
    public string? MedicalHistory { get; set; }
    public bool IsArchived { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<PatientAllergy> Allergies { get; set; } = [];
}

public class PatientAllergy
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public string Substance { get; set; } = "";
    public string? Reaction { get; set; }
}

public enum AppointmentStatus { Scheduled, CheckedIn, InProgress, Completed, Cancelled, NoShow }

public class Appointment
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public Guid DoctorId { get; set; }
    public Doctor Doctor { get; set; } = null!;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public AppointmentStatus Status { get; set; }
    public string? CancellationReason { get; set; }
    public Examination? Examination { get; set; }
}

public class Examination
{
    public Guid Id { get; set; }
    public Guid AppointmentId { get; set; }
    public string ChiefComplaint { get; set; } = "";
    public string? Observations { get; set; }
    public string? TreatmentNotes { get; set; }
    public string? FollowUpRecommendation { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<Diagnosis> Diagnoses { get; set; } = [];
}

public class Diagnosis
{
    public Guid Id { get; set; }
    public Guid ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;
    public string Description { get; set; } = "";
}

public class ClinicService
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
}

public class PatientCharge
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public Guid ClinicServiceId { get; set; }
    public ClinicService ClinicService { get; set; } = null!;
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public enum PaymentMethod { Cash, Card }

public class Payment
{
    public Guid Id { get; set; }
    public Guid PatientChargeId { get; set; }
    public PatientCharge PatientCharge { get; set; } = null!;
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
}

public class AuditLog
{
    public long Id { get; set; }
    public Guid? UserId { get; set; }
    public string Action { get; set; } = "";
    public string RecordType { get; set; } = "";
    public string RecordId { get; set; } = "";
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}

public class ClinicSettings
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "MedCore Clinic";
    public string TimeZoneId { get; set; } = "UTC";
}
