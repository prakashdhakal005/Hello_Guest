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

## Quick Start (Full Docker Dev Stack — Recommended)

Start **PostgreSQL, pgAdmin 4, API, Hangfire Worker, and React Frontend** in one command:

```bash
docker compose -f deployment/docker-compose.dev.yml up -d --build
```

- **Frontend Dashboard:** http://localhost:5173
- **API & Swagger:** http://localhost:5000/swagger
- **Hangfire Job Monitor (SuperAdmin):** http://localhost:5000/hangfire
- **pgAdmin 4 Database UI:** http://localhost:5050

## Alternative: Run Services Directly on Host

1. Copy environment template:
   ```bash
   cp deployment/.env.example deployment/.env
   ```
2. Start only PostgreSQL and pgAdmin 4 via Docker Compose:
   ```bash
   docker compose -f deployment/docker-compose.dev.yml up -d postgres pgadmin
   ```
3. Run backend API and Worker:
   ```bash
   dotnet restore backend/HelloGuest.sln
   dotnet run --project backend/HelloGuest.API
   dotnet run --project backend/HelloGuest.Worker
   ```
4. Run frontend dashboard:
   ```bash
   cd frontend/hello-guest-dashboard
   npm install
   npm run dev
   ```
5. Run automated tests:
   ```bash
   dotnet test backend/HelloGuest.sln
   ```
