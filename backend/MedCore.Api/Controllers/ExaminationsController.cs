using System.ComponentModel.DataAnnotations;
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
[Route("api/examinations")]
[Authorize(Roles = "Doctor")]
public class ExaminationsController(MedCoreDbContext db, IAntiforgery antiforgery) : ControllerBase
{
    public record ExaminationRequest(Guid AppointmentId, [Required, MaxLength(1000)] string ChiefComplaint, string? Observations, string? TreatmentNotes, string? FollowUpRecommendation, List<string> Diagnoses);
    public record ExaminationResponse(Guid Id, Guid AppointmentId, string PatientName, DateTime AppointmentAt, string ChiefComplaint, string? Observations, string? TreatmentNotes, string? FollowUpRecommendation, List<string> Diagnoses, DateTime? CompletedAt);

    [HttpGet]
    public async Task<IActionResult> History([FromQuery] Guid? patientId, CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var query = db.Examinations.AsNoTracking().Where(e => db.Appointments.Any(a => a.Id == e.AppointmentId && a.Doctor.Staff.UserId == userId));
        if (patientId.HasValue) query = query.Where(e => db.Appointments.Any(a => a.Id == e.AppointmentId && a.PatientId == patientId.Value));
        var items = await query.OrderByDescending(e => db.Appointments.Where(a => a.Id == e.AppointmentId).Select(a => a.StartsAt).First()).Take(100)
            .Select(e => new ExaminationResponse(e.Id, e.AppointmentId, db.Appointments.Where(a => a.Id == e.AppointmentId).Select(a => a.Patient.FirstName + " " + a.Patient.LastName).First(), db.Appointments.Where(a => a.Id == e.AppointmentId).Select(a => a.StartsAt).First(), e.ChiefComplaint, e.Observations, e.TreatmentNotes, e.FollowUpRecommendation, e.Diagnoses.Select(d => d.Description).ToList(), e.CompletedAt)).ToListAsync(cancellationToken);
        return Ok(items);
    }

    [HttpPost]
    public async Task<IActionResult> Complete(ExaminationRequest request, CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext)) return BadRequest();
        if (request.AppointmentId == Guid.Empty || string.IsNullOrWhiteSpace(request.ChiefComplaint) || request.Diagnoses.Any(d => string.IsNullOrWhiteSpace(d) || d.Length > 500)) return ValidationProblem("Invalid examination details.");
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var appointment = await db.Appointments.Include(a => a.Doctor.Staff).Include(a => a.Examination).SingleOrDefaultAsync(a => a.Id == request.AppointmentId, cancellationToken);
        if (appointment is null || appointment.Doctor.Staff.UserId != userId) return NotFound();
        if (appointment.Status != AppointmentStatus.InProgress || appointment.Examination is not null) return Conflict("Examination cannot be completed for this appointment.");
        var examination = new Examination { Id = Guid.NewGuid(), AppointmentId = request.AppointmentId, ChiefComplaint = request.ChiefComplaint.Trim(), Observations = request.Observations, TreatmentNotes = request.TreatmentNotes, FollowUpRecommendation = request.FollowUpRecommendation, Diagnoses = request.Diagnoses.Select(d => new Diagnosis { Id = Guid.NewGuid(), Description = d.Trim() }).ToList(), CompletedAt = DateTime.UtcNow };
        appointment.Status = AppointmentStatus.Completed;
        db.Examinations.Add(examination);
        db.AuditLogs.Add(new AuditLog { UserId = userId, Action = "ExaminationCompleted", RecordType = "Examination", RecordId = examination.Id.ToString() });
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: "23505" }) { return Conflict("Examination already exists."); }
        return Created($"/api/examinations/{examination.Id}", new { examination.Id });
    }
}
