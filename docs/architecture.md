# Architecture

```mermaid
flowchart LR
  Browser[Angular browser client] --> API[ASP.NET Core API]
  API --> Identity[ASP.NET Core Identity]
  API --> EF[EF Core]
  Identity --> EF
  EF --> PG[(PostgreSQL)]
```

The API is a single deployable application. EF Core owns persistence and migrations. Angular is deployed as static assets behind a reverse proxy.
