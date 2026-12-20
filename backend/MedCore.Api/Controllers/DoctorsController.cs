using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using MedCore.Api.Data;
using MedCore.Api.Entities;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MedCore.Api.Controllers;

[ApiController]
[Route("api/doctors")]
[Authorize(Roles = "Administrator,Receptionist,Doctor")]
public class DoctorsController(MedCoreDbContext db, UserManager<ApplicationUser> users, IAntiforgery antiforgery) : ControllerBase
{
    public record WorkingHoursRequest(DayOfWeek DayOfWeek, TimeOnly StartsAt, TimeOnly EndsAt);
    public record DoctorRequest([Required, EmailAddress] string Email, [Required] string Password, [Required, MaxLength(160)] string FullName, [Required, MaxLength(100)] string Department, [Required, MaxLength(100)] string Specialty, int AppointmentMinutes, List<WorkingHoursRequest> WorkingHours);
    public record DoctorResponse(Guid Id, string FullName, string Department, string Specialty, int AppointmentMinutes, bool IsActive, List<WorkingHoursRequest> WorkingHours);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var query = db.Doctors.AsNoTracking();
        if (User.IsInRole("Doctor"))
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            query = query.Where(d => d.Staff.UserId == userId);
        }
        var doctors = await query.OrderBy(d => d.Staff.User.FullName).Select(d => new DoctorResponse(d.Id, d.Staff.User.FullName, d.Department.Name, d.Specialty, d.AppointmentMinutes, d.Staff.IsActive, d.WorkingHours.OrderBy(h => h.DayOfWeek).Select(h => new WorkingHoursRequest(h.DayOfWeek, h.StartsAt, h.EndsAt)).ToList())).ToListAsync(cancellationToken);
        return Ok(doctors);
    }

    [HttpPost]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Create(DoctorRequest request, CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext)) return BadRequest();
        if (request.AppointmentMinutes is < 5 or > 240 || request.WorkingHours.Count == 0 || request.WorkingHours.GroupBy(x => x.DayOfWeek).Any(g => g.Count() > 1) || request.WorkingHours.Any(h => h.StartsAt >= h.EndsAt)) return ValidationProblem("Invalid working hours or appointment duration.");
        if (await users.FindByEmailAsync(request.Email) is not null) return Conflict("Email already exists.");
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = request.Email, Email = request.Email, FullName = request.FullName.Trim() };
        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded) return ValidationProblem(new ValidationProblemDetails(created.Errors.GroupBy(e => e.Code).ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray())));
        await users.AddToRoleAsync(user, "Doctor");
        var department = await db.Departments.SingleOrDefaultAsync(d => d.Name == request.Department.Trim(), cancellationToken) ?? new Department { Id = Guid.NewGuid(), Name = request.Department.Trim() };
        var doctor = new Doctor { Id = Guid.NewGuid(), Staff = new Staff { Id = Guid.NewGuid(), UserId = user.Id, JobTitle = "Doctor" }, Department = department, Specialty = request.Specialty.Trim(), AppointmentMinutes = request.AppointmentMinutes, WorkingHours = request.WorkingHours.Select(h => new DoctorWorkingHours { Id = Guid.NewGuid(), DayOfWeek = h.DayOfWeek, StartsAt = h.StartsAt, EndsAt = h.EndsAt }).ToList() };
        db.Doctors.Add(doctor);
        db.AuditLogs.Add(new AuditLog { UserId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), Action = "DoctorCreated", RecordType = "Doctor", RecordId = doctor.Id.ToString() });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Created($"/api/doctors/{doctor.Id}", new DoctorResponse(doctor.Id, user.FullName, department.Name, doctor.Specialty, doctor.AppointmentMinutes, true, request.WorkingHours));
    }
}
