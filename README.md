# MedCore

MedCore is a clinic management application built with ASP.NET Core 10, Angular 22, EF Core, and PostgreSQL 17. Use fictional demonstration records only. MedCore is not approved for production healthcare use.

## Features

- Administrator and doctor login with role-based API access
- Patient registration, search, and directory
- Doctor registration and working hours
- Daily appointments, rescheduling, check-in, and status changes
- Examination completion and history

## Screenshots

All patient and clinical information shown below is fictional.

![Login screen](docs/screenshots/login.png)

![Patient directory](docs/screenshots/patients.png)

![Daily appointments](docs/screenshots/appointments.png)

![Doctor schedules](docs/screenshots/doctors.png)

![Examination history](docs/screenshots/examinations.png)

## Architecture

The repository contains one ASP.NET Core API (`backend/MedCore.Api`), an Angular client (`frontend`), PostgreSQL persistence, and xUnit tests (`backend/MedCore.Tests`). See the [architecture diagram](docs/architecture.md) and [database schema](docs/database-schema.md).

## Local setup

Install .NET 10 SDK, Node 26, npm, and Docker Desktop. Copy `.env.example` to `.env` and replace the local PostgreSQL password. The Docker PostgreSQL port is bound to `127.0.0.1:5433`.

```sh
docker compose up -d db
cd backend/MedCore.Api
ConnectionStrings__Default='Host=localhost;Port=5433;Database=medcore;Username=medcore;Password=YOUR_LOCAL_PASSWORD' dotnet ef database update
ConnectionStrings__Default='Host=localhost;Port=5433;Database=medcore;Username=medcore;Password=YOUR_LOCAL_PASSWORD' dotnet run
```

For a local development administrator, set `BootstrapAdmin__Email` and `BootstrapAdmin__Password` on the API process in Development, or set `BOOTSTRAP_ADMIN_EMAIL` and `BOOTSTRAP_ADMIN_PASSWORD` in `.env` for Compose. Use a unique password of at least 12 characters. In another terminal, run `cd frontend && npm ci && npm start -- --proxy-config proxy.conf.json`. The proxy targets the API on port 5087, so start the API with `ASPNETCORE_URLS=http://localhost:5087` and `--no-launch-profile`. The full Compose configuration can be started with `docker compose up --build`; database migrations must be applied before using database features.

Build with `dotnet build backend/MedCore.slnx` and `cd frontend && npm run build`. Run backend tests with `MEDCORE_TEST_CONNECTION='Host=localhost;Port=5433;Database=postgres;Username=medcore;Password=YOUR_LOCAL_PASSWORD' dotnet test backend/MedCore.slnx`. The test creates and drops its own PostgreSQL database. OpenAPI is available at `/openapi/v1.json` in development.

## Configuration

`ConnectionStrings__Default` is required by the API. The Compose configuration reads `POSTGRES_DB`, `POSTGRES_USER`, and `POSTGRES_PASSWORD` from `.env`. Do not commit `.env` or use demonstration passwords in production. Terminate HTTPS at a trusted reverse proxy in production and supply secrets through the deployment environment.

## Security and limitations

The schema includes ASP.NET Core Identity, audit log storage, payment idempotency keys, and a PostgreSQL exclusion constraint for doctor appointment overlaps. Financial operations, reports, and several administrative workflows are not implemented. Do not enter real patient data.

## License

No license has been selected yet; all rights are reserved until the project owner chooses one.
