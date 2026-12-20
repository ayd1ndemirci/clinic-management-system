using System.Globalization;
using System.Security.Claims;
using MedCore.Api.Data;
using MedCore.Api.Entities;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MedCore.Api.Controllers;

[ApiController]
[Route("api/appointments")]
[Authorize(Roles = "Administrator,Receptionist,Doctor")]
public class AppointmentsController(MedCoreDbContext db, IAntiforgery antiforgery, IConfiguration configuration) : ControllerBase
{
    public record AppointmentRequest(Guid PatientId, Guid DoctorId, string LocalStart);
    public record StatusRequest(AppointmentStatus Status, string? Reason);
    public record AppointmentResponse(Guid Id, Guid PatientId, string PatientName, Guid DoctorId, string DoctorName, DateTime StartsAt, DateTime EndsAt, AppointmentStatus Status);

    private async Task<TimeZoneInfo> ClinicTimeZone(CancellationToken cancellationToken)
    {
        var id = await db.ClinicSettings.Select(s => s.TimeZoneId).FirstOrDefaultAsync(cancellationToken) ?? configuration["Clinic:TimeZoneId"] ?? "UTC";
        return TimeZoneInfo.FindSystemTimeZoneById(id);
    }

    [HttpGet("settings")]
    public async Task<IActionResult> Settings(CancellationToken cancellationToken) => Ok(new { timeZoneId = (await ClinicTimeZone(cancellationToken)).Id });

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DateOnly date, [FromQuery] Guid? doctorId, CancellationToken cancellationToken)
    {
        if (date == default) return BadRequest();
        var timeZone = await ClinicTimeZone(cancellationToken);
        var startLocal = date.ToDateTime(TimeOnly.MinValue);
        var endLocal = date.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var start = TimeZoneInfo.ConvertTimeToUtc(startLocal, timeZone);
        var end = TimeZoneInfo.ConvertTimeToUtc(endLocal, timeZone);
        var query = db.Appointments.AsNoTracking().Where(a => a.StartsAt >= start && a.StartsAt < end);
        if (doctorId.HasValue) query = query.Where(a => a.DoctorId == doctorId.Value);
        if (User.IsInRole("Doctor"))
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            query = query.Where(a => a.Doctor.Staff.UserId == userId);
        }
        var appointments = await query.OrderBy(a => a.StartsAt).Select(a => new AppointmentResponse(a.Id, a.PatientId, a.Patient.FirstName + " " + a.Patient.LastName, a.DoctorId, a.Doctor.Staff.User.FullName, a.StartsAt, a.EndsAt, a.Status)).ToListAsync(cancellationToken);
        return Ok(appointments);
    }

    [HttpPost]
    [Authorize(Roles = "Administrator,Receptionist")]
    public async Task<IActionResult> Create(AppointmentRequest request, CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext)) return BadRequest();
        var result = await ValidateSchedule(request, cancellationToken);
        if (result.Error is not null) return result.Error;
        var appointment = new Appointment { Id = Guid.NewGuid(), PatientId = request.PatientId, DoctorId = request.DoctorId, StartsAt = result.Start, EndsAt = result.End, Status = AppointmentStatus.Scheduled };
        db.Appointments.Add(appointment);
        RecordAudit("AppointmentCreated", appointment.Id);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: "23P01" }) { return Conflict("Doctor already has an appointment at that time."); }
        return Created($"/api/appointments/{appointment.Id}", new { appointment.Id });
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Administrator,Receptionist")]
    public async Task<IActionResult> Reschedule(Guid id, AppointmentRequest request, CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext)) return BadRequest();
        var appointment = await db.Appointments.FindAsync([id], cancellationToken);
        if (appointment is null) return NotFound();
        if (appointment.Status != AppointmentStatus.Scheduled) return Conflict("Only scheduled appointments can be moved.");
        var result = await ValidateSchedule(request, cancellationToken);
        if (result.Error is not null) return result.Error;
        appointment.PatientId = request.PatientId; appointment.DoctorId = request.DoctorId; appointment.StartsAt = result.Start; appointment.EndsAt = result.End;
        RecordAudit("AppointmentRescheduled", id);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: "23P01" }) { return Conflict("Doctor already has an appointment at that time."); }
        return NoContent();
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> ChangeStatus(Guid id, StatusRequest request, CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext)) return BadRequest();
        var appointment = await db.Appointments.Include(a => a.Doctor.Staff).SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (appointment is null) return NotFound();
        var doctorOwns = User.IsInRole("Doctor") && appointment.Doctor.Staff.UserId.ToString() == User.FindFirstValue(ClaimTypes.NameIdentifier);
        var receptionist = User.IsInRole("Administrator") || User.IsInRole("Receptionist");
        var valid = appointment.Status switch
        {
            AppointmentStatus.Scheduled => receptionist && request.Status is AppointmentStatus.CheckedIn or AppointmentStatus.Cancelled or AppointmentStatus.NoShow,
            AppointmentStatus.CheckedIn => doctorOwns && request.Status == AppointmentStatus.InProgress || receptionist && request.Status == AppointmentStatus.Cancelled,
            _ => false
        };
        if (!valid) return Conflict("Invalid appointment status transition.");
        if (request.Status == AppointmentStatus.CheckedIn && DateTime.UtcNow < appointment.StartsAt.AddMinutes(-30)) return Conflict("Check-in is not open yet.");
        if (request.Status == AppointmentStatus.NoShow && DateTime.UtcNow < appointment.StartsAt) return Conflict("Appointment has not started yet.");
        if (request.Status == AppointmentStatus.Cancelled && string.IsNullOrWhiteSpace(request.Reason)) return ValidationProblem("Cancellation reason is required.");
        appointment.Status = request.Status;
        if (request.Status == AppointmentStatus.Cancelled) appointment.CancellationReason = request.Reason!.Trim();
        RecordAudit("AppointmentStatusChanged", id);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<(DateTime Start, DateTime End, IActionResult? Error)> ValidateSchedule(AppointmentRequest request, CancellationToken cancellationToken)
    {
        if (!DateTime.TryParseExact(request.LocalStart, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)) return (default, default, BadRequest("Invalid local start time."));
        var timeZone = await ClinicTimeZone(cancellationToken);
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (timeZone.IsInvalidTime(local) || timeZone.IsAmbiguousTime(local)) return (default, default, BadRequest("Ambiguous or invalid local time."));
        var patientExists = await db.Patients.AnyAsync(p => p.Id == request.PatientId && !p.IsArchived, cancellationToken);
        var doctor = await db.Doctors.Include(d => d.Staff).Include(d => d.WorkingHours).SingleOrDefaultAsync(d => d.Id == request.DoctorId, cancellationToken);
        if (!patientExists || doctor is null || !doctor.Staff.IsActive) return (default, default, NotFound());
        var hours = doctor.WorkingHours.SingleOrDefault(h => h.DayOfWeek == local.DayOfWeek);
        var localEnd = local.AddMinutes(doctor.AppointmentMinutes);
        if (hours is null || TimeOnly.FromDateTime(local) < hours.StartsAt || TimeOnly.FromDateTime(localEnd) > hours.EndsAt || localEnd.Date != local.Date) return (default, default, ValidationProblem("Appointment is outside the doctor's working hours."));
        var start = TimeZoneInfo.ConvertTimeToUtc(local, timeZone);
        if (start < DateTime.UtcNow) return (default, default, ValidationProblem("Appointment must be in the future."));
        return (start, start.AddMinutes(doctor.AppointmentMinutes), null);
    }

    private void RecordAudit(string action, Guid id) => db.AuditLogs.Add(new AuditLog { UserId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), Action = action, RecordType = "Appointment", RecordId = id.ToString() });
}
