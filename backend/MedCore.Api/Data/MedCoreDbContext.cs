using MedCore.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MedCore.Api.Data;

public class MedCoreDbContext(DbContextOptions<MedCoreDbContext> options) : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<DoctorWorkingHours> DoctorWorkingHours => Set<DoctorWorkingHours>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<PatientAllergy> PatientAllergies => Set<PatientAllergy>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<Examination> Examinations => Set<Examination>();
    public DbSet<Diagnosis> Diagnoses => Set<Diagnosis>();
    public DbSet<ClinicService> ClinicServices => Set<ClinicService>();
    public DbSet<PatientCharge> PatientCharges => Set<PatientCharge>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ClinicSettings> ClinicSettings => Set<ClinicSettings>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<ApplicationUser>(e => { e.Property(x => x.FullName).HasMaxLength(160); e.HasOne(x => x.Staff).WithOne(x => x.User).HasForeignKey<Staff>(x => x.UserId).OnDelete(DeleteBehavior.Restrict); });
        builder.Entity<Department>(e => { e.Property(x => x.Name).HasMaxLength(100).IsRequired(); e.HasIndex(x => x.Name).IsUnique(); });
        builder.Entity<Staff>(e => { e.Property(x => x.JobTitle).HasMaxLength(100).IsRequired(); e.HasOne(x => x.Doctor).WithOne(x => x.Staff).HasForeignKey<Doctor>(x => x.StaffId).OnDelete(DeleteBehavior.Restrict); });
        builder.Entity<Doctor>(e => { e.Property(x => x.Specialty).HasMaxLength(100).IsRequired(); e.ToTable(t => t.HasCheckConstraint("CK_Doctor_AppointmentMinutes", "\"AppointmentMinutes\" > 0")); });
        builder.Entity<DoctorWorkingHours>(e => { e.HasIndex(x => new { x.DoctorId, x.DayOfWeek }).IsUnique(); e.ToTable(t => t.HasCheckConstraint("CK_WorkingHours_Range", "\"EndsAt\" > \"StartsAt\"")); });
        builder.Entity<Patient>(e => { e.Property(x => x.PatientNumber).ValueGeneratedOnAdd(); e.HasIndex(x => x.PatientNumber).IsUnique(); e.Property(x => x.FirstName).HasMaxLength(100).IsRequired(); e.Property(x => x.LastName).HasMaxLength(100).IsRequired(); e.Property(x => x.Email).HasMaxLength(254); e.Property(x => x.Phone).HasMaxLength(40); e.Property(x => x.EmergencyContact).HasMaxLength(200); e.HasIndex(x => new { x.LastName, x.FirstName }); });
        builder.Entity<PatientAllergy>(e => { e.Property(x => x.Substance).HasMaxLength(120).IsRequired(); e.Property(x => x.Reaction).HasMaxLength(300); });
        builder.Entity<Appointment>(e => { e.HasIndex(x => new { x.DoctorId, x.StartsAt }); e.ToTable(t => t.HasCheckConstraint("CK_Appointment_Range", "\"EndsAt\" > \"StartsAt\"")); e.HasOne(x => x.Examination).WithOne().HasForeignKey<Examination>(x => x.AppointmentId); });
        builder.Entity<Examination>(e => e.Property(x => x.ChiefComplaint).HasMaxLength(1000).IsRequired());
        builder.Entity<Diagnosis>(e => e.Property(x => x.Description).HasMaxLength(500).IsRequired());
        builder.Entity<ClinicService>(e => { e.Property(x => x.Name).HasMaxLength(160).IsRequired(); e.Property(x => x.Price).HasPrecision(12, 2); e.ToTable(t => t.HasCheckConstraint("CK_Service_Price", "\"Price\" >= 0")); });
        builder.Entity<PatientCharge>(e => { e.Property(x => x.Amount).HasPrecision(12, 2); e.ToTable(t => t.HasCheckConstraint("CK_Charge_Amount", "\"Amount\" > 0")); });
        builder.Entity<Payment>(e => { e.Property(x => x.Amount).HasPrecision(12, 2); e.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired(); e.HasIndex(x => x.IdempotencyKey).IsUnique(); e.ToTable(t => t.HasCheckConstraint("CK_Payment_Amount", "\"Amount\" > 0")); });
        builder.Entity<AuditLog>(e => { e.Property(x => x.Action).HasMaxLength(100).IsRequired(); e.Property(x => x.RecordType).HasMaxLength(100).IsRequired(); e.Property(x => x.RecordId).HasMaxLength(100).IsRequired(); e.HasIndex(x => x.OccurredAt); });
        builder.Entity<ClinicSettings>(e => { e.Property(x => x.Name).HasMaxLength(160).IsRequired(); e.Property(x => x.TimeZoneId).HasMaxLength(100).IsRequired(); });
    }
}
