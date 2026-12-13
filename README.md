# SalesFlow — Multi-Tenant SaaS CRM | Backend

![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![C%23](https://img.shields.io/badge/C%23-Backend-239120)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-Database-4169E1?logo=postgresql&logoColor=white)
![Architecture](https://img.shields.io/badge/Architecture-Onion-334155)

SalesFlow is an independent full-stack portfolio project that models the sales operations of a multi-tenant business. It connects customer relationship management, sales opportunities, inventory, quotations, orders, invoices and payment records in one application.

**Companion repository:** [SalesFlow Frontend](https://github.com/Umidshamdin/salesflow-frontend)

## Engineering highlights

- Shared PostgreSQL database with tenant-scoped entities, EF Core global query filters and tenant write validation.
- ASP.NET Core Identity, JWT bearer authentication, workspace selection and role-based authorization.
- Layered Onion Architecture with domain rules separated from persistence and HTTP concerns.
- Commercial workflows with explicit status transitions, decimal monetary calculations and concurrency checks.
- Inventory movement history and stock deduction when an order is fulfilled, rather than when a quotation is created.
- OpenAPI documentation, centralized exception handling, authentication rate limiting and domain unit tests.

## Features

| Module | Capabilities |
| --- | --- |
| Workspace management | Tenant creation and switching, organization settings, members and invitations |
| CRM | Customers, contacts, leads, lead conversion, notes and activities |
| Sales | Deals, pipeline stages, product lines, sales probabilities and tasks |
| Catalog & inventory | Physical products and services, stock movements, minimum stock and availability |
| Commercial documents | Quotations, acceptance/rejection, orders, invoices and PDF downloads |
| Payments | Partial and full payment recording against invoices |
| Analytics | Sales dashboard, goals and business metrics |
| Administration | Notifications, read receipts, audit events, tags and custom-field APIs |

## Architecture

```mermaid
flowchart LR
    UI[React / TypeScript] --> API[ASP.NET Core API]
    API --> APP[Application]
    API --> INFRA[Infrastructure]
    INFRA --> APP
    APP --> DOMAIN[Domain]
    INFRA --> DOMAIN
    INFRA --> DB[(PostgreSQL)]
```

Arrows between backend layers represent dependencies. The API acts as the composition root for dependency injection.

```text
src/
  SalesFlow.Domain/          Business entities, enums and domain rules
  SalesFlow.Application/     Use cases, DTOs and persistence abstractions
  SalesFlow.Infrastructure/  EF Core, Identity, repositories and migrations
  SalesFlow.Api/             Controllers, JWT, middleware and PDF documents
tests/
  SalesFlow.UnitTests/       Domain-level tests
SalesFlow.slnx
```

### Tenant isolation

The selected workspace is represented by a `tenant_id` claim in the JWT. Tenant-scoped database queries are filtered against the current tenant, and persistence validates tenant ownership when saving changes. Workspace membership and role checks are enforced by application services. These are application-level isolation controls, not a claim of PostgreSQL row-level security or an independently audited security boundary.

### Sales lifecycle

```mermaid
flowchart LR
    A[Lead] --> B[Customer]
    B --> C[Deal]
    C --> D[Quotation]
    D -->|Accepted| E[Order]
    E -->|Fulfilled| F[Invoice]
    F -->|Issued| G[Payment record]
    E -->|Fulfilled| H[Stock movement]
```

The workflow supports physical products and services. Stock is reduced on fulfillment for inventory-tracked products. Invoice payments are recorded in the CRM; the project does not integrate an external payment gateway or government e-invoicing service.

## Technology stack

C# · .NET 10 · ASP.NET Core Web API · Entity Framework Core · PostgreSQL / Npgsql · ASP.NET Core Identity · JWT · Swagger / OpenAPI · PDFsharp · xUnit

## Local development

### Prerequisites

- .NET 10 SDK and a compatible `dotnet-ef` 10.x tool
- PostgreSQL with a local development database and user
- Git

The following commands use PowerShell.

```powershell
git clone https://github.com/Umidshamdin/salesflow-backend.git
cd salesflow-backend
dotnet restore SalesFlow.slnx
```

### Configuration

Configure non-sensitive settings in `src/SalesFlow.Api/appsettings.json`, using the following example if needed. Keep your existing issuer and audience if the application is already configured.

```json
{
  "Jwt": {
    "Issuer": "SalesFlow",
    "Audience": "SalesFlow",
    "ExpiryMinutes": 60
  },
  "Cors": {
    "AllowedOrigins": ["http://localhost:5173"]
  }
}
```

In Visual Studio, right-click `SalesFlow.Api` and select **Manage User Secrets**. Set the following keys in the local secrets file (replace placeholders with your own values):

```json
{
  "ConnectionStrings:SalesFlow": "Host=localhost;Port=5432;Database=salesflow_dev;Username=YOUR_LOCAL_USER;Password=YOUR_LOCAL_PASSWORD",
  "Jwt:SigningKey": "YOUR_RANDOM_SIGNING_KEY"
}
```

Generate a cryptographically random signing key of at least 32 bytes. User Secrets are for local development only. For deployed environments, use a secure configuration provider or environment variables such as `ConnectionStrings__SalesFlow` and `Jwt__SigningKey`. Never commit actual credentials.

### Database migrations

The EF design-time factory reads `SALESFLOW_CONNECTION_STRING`. Load it from User Secrets without printing its value:

```powershell
$entry = dotnet user-secrets list --project src/SalesFlow.Api | Where-Object { $_ -match '^ConnectionStrings:SalesFlow = ' }
$env:SALESFLOW_CONNECTION_STRING = $entry -replace '^ConnectionStrings:SalesFlow = ', ''
if (-not $env:SALESFLOW_CONNECTION_STRING) { throw 'Configure the local connection string first.' }
dotnet ef migrations list --project src/SalesFlow.Infrastructure --startup-project src/SalesFlow.Api
dotnet ef database update --project src/SalesFlow.Infrastructure --startup-project src/SalesFlow.Api
```

If the checked-out model has pending changes, a maintainer must create and review the missing migration before applying it. Back up any existing database first. Do not generate a duplicate migration if it is already committed.

### Run the API

```powershell
dotnet dev-certs https --trust
dotnet run --project src/SalesFlow.Api --launch-profile https
```

- Swagger UI: <https://localhost:7206/swagger>
- API base URL: <https://localhost:7206/api>

Register a user, log in, create or select a workspace, and authorize Swagger with the workspace JWT for tenant-scoped requests.

## API overview

| Endpoint group | Purpose |
| --- | --- |
| `/api/auth` | Registration, login, session and workspace selection |
| `/api/tenants` | Workspace and organization management |
| `/api/customers`, `/api/leads`, `/api/deals` | CRM records and sales opportunities |
| `/api/catalog/products`, `/api/inventory` | Product and stock operations |
| `/api/quotes`, `/api/orders`, `/api/invoices` | Commercial workflow and payments |
| `/api/sales-dashboard` | Sales dashboard |

See Swagger for complete routes, request schemas and authentication requirements.

## Testing

```powershell
dotnet test SalesFlow.slnx
```

Domain tests cover business rules including inventory constraints, invitation acceptance, lead editing and monetary precision. Integration tests against PostgreSQL, cross-tenant authorization tests and deployment smoke tests are recommended next steps.

## Scope and roadmap

This is a portfolio application, not a production-certified CRM. Inventory currently uses a single stock model without warehouse allocation or reservations. SMTP is optional for invitations. The next engineering milestones are automated integration tests, Docker Compose, CI/CD and a hosted demonstration.

## Author

**Umid Shamdinli** — Full Stack .NET Developer

[LinkedIn](https://www.linkedin.com/in/umidshamdinli) · [GitHub](https://github.com/Umidshamdin)
