# Hello Guest — Every Guest Matters

Multi-tenant Restaurant Guest Relationship Management (CRM) and Hospitality Management SaaS platform built with ASP.NET Core (.NET 10), PostgreSQL, Hangfire, React, TypeScript, and Material UI.

## Repository Structure

```text
HelloGuest/
├── backend/
│   ├── HelloGuest.API/              # REST API, Auth, RBAC, Tenant Middleware, Swagger
│   ├── HelloGuest.Application/      # Business modules, DTOs, Validators, Abstractions
│   ├── HelloGuest.Domain/           # Entities, Enums, Value Objects, Domain Rules
│   ├── HelloGuest.Infrastructure/   # EF Core, PostgreSQL, Hangfire, Security, Integrations
│   ├── HelloGuest.Worker/           # Background jobs (Birthday scanner, Outbox, Holds)
│   └── HelloGuest.Tests/            # Unit, Integration, RBAC & Tenant Isolation Tests
├── frontend/
│   └── hello-guest-dashboard/       # React + TypeScript + Vite + MUI SaaS Dashboard
├── deployment/
│   ├── docker-compose.yml           # Production VPS stack (Nginx + SPA + API + Worker + Postgres)
│   ├── docker-compose.dev.yml       # Local development PostgreSQL + services
│   ├── nginx/
│   └── scripts/                     # Backup, restore & health monitoring scripts
└── docs/
```

## Quick Start (Local Code Debugging + Docker PostgreSQL / pgAdmin — Default)

`deployment/docker-compose.dev.yml` starts **PostgreSQL (5432)** and **pgAdmin 4 (5050)** in Docker while keeping **API**, **Worker**, and **Frontend** running directly from source code on your machine for fast editing and breakpoint debugging:

1. Start PostgreSQL and pgAdmin 4:
   ```bash
   docker compose -f deployment/docker-compose.dev.yml up -d
   ```
2. **Option A — Breakpoint Debugging (VS Code / Antigravity / Cursor):**
   Open **Run and Debug (`Ctrl+Shift+D`)** and launch **`Debug Local Dev (API + Worker + Frontend)`** (or debug individual targets `Debug API`, `Debug Worker`, `Debug Frontend`).
3. **Option B — Single-Command CLI Runner (Windows PowerShell):**
   ```powershell
   powershell -ExecutionPolicy Bypass -File deployment/scripts/start-local-dev.ps1
   ```
4. **Option C — Run Each Process Manually in Separate Terminals:**
   ```bash
   dotnet run --project backend/HelloGuest.API
   dotnet run --project backend/HelloGuest.Worker
   cd frontend/hello-guest-dashboard && npm run dev
   ```

- **Frontend Dashboard:** http://localhost:5173
- **API & Swagger:** http://localhost:5000/swagger
- **Hangfire Job Monitor (SuperAdmin):** http://localhost:5000/hangfire
- **pgAdmin 4 Database UI:** http://localhost:5050

## Optional: Full Containerized Dev Stack

If you want `api`, `worker`, and `frontend` running inside Docker containers too, use the `containers` profile:

```bash
docker compose -f deployment/docker-compose.dev.yml --profile containers up -d --build
```

## Automated Tests

```bash
dotnet test backend/HelloGuest.sln
```
