using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using MedCore.Api.Data;
using MedCore.Api.Entities;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MedCore.Api.Controllers;

[ApiController]
[Route("api/patients")]
[Authorize(Roles = "Administrator,Receptionist")]
public class PatientsController(MedCoreDbContext db, IAntiforgery antiforgery) : ControllerBase
{
    public record PatientRequest([Required, MaxLength(100)] string FirstName, [Required, MaxLength(100)] string LastName, DateOnly DateOfBirth, [EmailAddress] string? Email, [MaxLength(40)] string? Phone, [MaxLength(200)] string? EmergencyContact);
    public record PatientResponse(Guid Id, long PatientNumber, string FirstName, string LastName, DateOnly DateOfBirth, string? Email, string? Phone, string? EmergencyContact, bool IsArchived);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100) return BadRequest();
        var patients = db.Patients.AsNoTracking().Where(p => !p.IsArchived);
        if (!string.IsNullOrWhiteSpace(search)) patients = patients.Where(p => EF.Functions.ILike(p.FirstName, $"%{search}%") || EF.Functions.ILike(p.LastName, $"%{search}%") || p.PatientNumber.ToString() == search);
        var total = await patients.CountAsync(cancellationToken);
        var items = await patients.OrderBy(p => p.LastName).ThenBy(p => p.FirstName).Skip((page - 1) * pageSize).Take(pageSize).Select(p => new PatientResponse(p.Id, p.PatientNumber, p.FirstName, p.LastName, p.DateOfBirth, p.Email, p.Phone, p.EmergencyContact, p.IsArchived)).ToListAsync(cancellationToken);
        return Ok(new { total, items });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var patient = await db.Patients.AsNoTracking().Where(p => p.Id == id).Select(p => new PatientResponse(p.Id, p.PatientNumber, p.FirstName, p.LastName, p.DateOfBirth, p.Email, p.Phone, p.EmergencyContact, p.IsArchived)).SingleOrDefaultAsync(cancellationToken);
        return patient is null ? NotFound() : Ok(patient);
    }

    [HttpPost]
    public async Task<IActionResult> Create(PatientRequest request, CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext)) return BadRequest();
        if (request.DateOfBirth > DateOnly.FromDateTime(DateTime.UtcNow)) return ValidationProblem("Date of birth cannot be in the future.");
        var patient = new Patient { Id = Guid.NewGuid(), FirstName = request.FirstName.Trim(), LastName = request.LastName.Trim(), DateOfBirth = request.DateOfBirth, Email = request.Email, Phone = request.Phone, EmergencyContact = request.EmergencyContact };
        db.Patients.Add(patient);
        RecordAudit("PatientCreated", patient.Id);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = patient.Id }, new PatientResponse(patient.Id, patient.PatientNumber, patient.FirstName, patient.LastName, patient.DateOfBirth, patient.Email, patient.Phone, patient.EmergencyContact, patient.IsArchived));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, PatientRequest request, CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext)) return BadRequest();
        var patient = await db.Patients.FindAsync([id], cancellationToken);
        if (patient is null || patient.IsArchived) return NotFound();
        patient.FirstName = request.FirstName.Trim(); patient.LastName = request.LastName.Trim(); patient.DateOfBirth = request.DateOfBirth;
        patient.Email = request.Email; patient.Phone = request.Phone; patient.EmergencyContact = request.EmergencyContact;
        RecordAudit("PatientUpdated", patient.Id);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/archive")]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext)) return BadRequest();
        var patient = await db.Patients.FindAsync([id], cancellationToken);
        if (patient is null) return NotFound();
        patient.IsArchived = true;
        RecordAudit("PatientArchived", patient.Id);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
    private void RecordAudit(string action, Guid patientId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        db.AuditLogs.Add(new AuditLog { UserId = Guid.TryParse(userId, out var id) ? id : null, Action = action, RecordType = "Patient", RecordId = patientId.ToString() });
    }
}
