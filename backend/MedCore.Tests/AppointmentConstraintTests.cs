using MedCore.Api.Data;
using MedCore.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace MedCore.Tests;

public class AppointmentConstraintTests
{
    [Fact]
    public async Task Overlapping_appointments_for_a_doctor_are_rejected_by_postgresql()
    {
        var adminConnection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("MEDCORE_TEST_CONNECTION") ?? "Host=localhost;Port=5433;Database=postgres;Username=medcore;Password=change-this-local-password");
        var databaseName = "medcore_test_" + Guid.NewGuid().ToString("N");
        adminConnection.Database = "postgres";
        await using (var admin = new NpgsqlConnection(adminConnection.ConnectionString))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", admin);
            await create.ExecuteNonQueryAsync();
        }
        try
        {
            var testConnection = new NpgsqlConnectionStringBuilder(adminConnection.ConnectionString) { Database = databaseName };
            var options = new DbContextOptionsBuilder<MedCoreDbContext>().UseNpgsql(testConnection.ConnectionString).Options;
            await using var db = new MedCoreDbContext(options);
            await db.Database.MigrateAsync();
            var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "doctor@example.test", FullName = "Example Doctor" };
            var department = new Department { Id = Guid.NewGuid(), Name = "General" };
            var staff = new Staff { Id = Guid.NewGuid(), User = user, JobTitle = "Doctor" };
            var doctor = new Doctor { Id = Guid.NewGuid(), Staff = staff, Department = department, Specialty = "General" };
            var patient = new Patient { Id = Guid.NewGuid(), FirstName = "Casey", LastName = "Example", DateOfBirth = new DateOnly(1990, 1, 1) };
            db.AddRange(doctor, patient);
            await db.SaveChangesAsync();
            var start = new DateTime(2027, 1, 4, 9, 0, 0, DateTimeKind.Utc);
            db.Appointments.Add(new Appointment { Id = Guid.NewGuid(), DoctorId = doctor.Id, PatientId = patient.Id, StartsAt = start, EndsAt = start.AddMinutes(30) });
            await db.SaveChangesAsync();
            db.Appointments.Add(new Appointment { Id = Guid.NewGuid(), DoctorId = doctor.Id, PatientId = patient.Id, StartsAt = start.AddMinutes(15), EndsAt = start.AddMinutes(45) });
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal("23P01", (error.InnerException as PostgresException)?.SqlState);
        }
        finally
        {
            await using var admin = new NpgsqlConnection(adminConnection.ConnectionString);
            await admin.OpenAsync();
            await using var drop = new NpgsqlCommand($"DROP DATABASE \"{databaseName}\" WITH (FORCE)", admin);
            await drop.ExecuteNonQueryAsync();
        }
    }
}
