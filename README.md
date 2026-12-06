# Trillix

**Trillix is a multi-tenant SaaS platform for small businesses.** A merchant signs up, manages their
warehouse (products, stock, locations), follows their activity on a live dashboard, and gets an online
shop that Trillix generates and hosts for them.

It is a learning and portfolio project. Its purpose is to practise **system and platform design** and to
**manage a project from A to Z**: analysing requirements, designing the architecture, planning the work,
implementing, testing and shipping it.

---

## Vision

Trillix started as a single online shop. It is now a platform that hosts many independent shops
(**tenants**), each with its own catalog, stock, staff, customers and storefront.

| Actor | Who | Main goals |
|---|---|---|
| **Platform operator** | The Trillix team | Onboard merchants, manage plans and billing, monitor the platform |
| **Merchant staff** | The business owner and their employees (owner, manager, warehouse) | Manage the catalog and stock, process orders, configure the storefront, follow sales and stock on the dashboard |
| **Shopper** | The merchant's customers | Browse a merchant's storefront, manage a basket, order and pay, track orders |

### Product pillars

1. **Warehouse management**: products and variants, SKUs, stock movements (receipts, adjustments, sales, returns), warehouse locations, low-stock alerts.
2. **Merchant dashboard**: sales, orders, best sellers and stock health at a glance.
3. **Generated storefront**: a public shop for each merchant on `{store}.trillix.app` (custom domains later), built from the merchant's catalog and theme settings.
4. **Commerce**: basket, checkout, order lifecycle and online payments paid out to each merchant.

### MVP

> A merchant signs up → adds products and stock → their storefront goes live on its own subdomain →
> a shopper places an order → the stock and the dashboard update.

Anything outside this path waits until the path works end to end.

## Project management

The business requirements (the *cahier des charges*) live in this repository's **[Issues](../../issues)**.
Each issue describes a piece of business logic and acts as the specification for what gets built.
Issues are labelled `area:backend` or `area:frontend`, and work is delivered in the phases below.

---

## Roadmap

| Phase | Scope | Status |
|---|---|---|
| **0. Decisions** | Architecture decision records: tenancy model, identity, storefront rendering, repository layout | In progress |
| **1. Foundations** | Monorepo layout, onion architecture, Angular workspace, CI | In progress |
| **2. Tenancy + identity** | Tenants, merchant sign-up, staff roles, tenant-scoped data and isolation tests | Planned |
| **3. Catalog + inventory** | Per-tenant products, stock-movement ledger, locations, image storage, merchant dashboard UI | Planned |
| **4. Storefront + ordering** | Subdomain routing, server-rendered storefront, shopper accounts, basket, checkout | Planned |
| **5. Dashboard** | KPIs from read models: sales, orders, stock levels, low-stock alerts | Planned |
| **6. Payments + billing** | Sandbox payments per merchant, Trillix subscription plans | Planned |
| **7. Productionisation** | Docker, cloud deployment, monitoring per tenant, backups | Planned |

Already built (single-shop era): admin login with JWT and refresh-token rotation, product CRUD,
inventory update, image upload, and a static admin UI.

---

## Repository layout

One GitHub repository holding two self-contained halves. Each half builds, tests and deploys on its own;
they share only the HTTP API contract.

```
Trillix/
├── backend/                     .NET solution (open backend/Trillix.slnx)
│   ├── Trillix.slnx
│   └── src/
│       ├── Trillix.Domain/          Entities, repository interfaces, IUnitOfWork
│       ├── Trillix.Application/     Use-case services, ports, results
│       ├── Trillix.Infrastructure/  EF Core, migrations, repositories, Argon2, JWT, file storage
│       └── Trillix.Api/             Minimal API endpoints, authentication, composition root
├── frontend/                    Angular workspace (open frontend/ in your editor)
│   └── projects/
│       ├── merchant-admin/          Merchant dashboard (browser app)
│       ├── storefront/              Public shop (server-side rendering)
│       └── api-client/              Shared typed API client
├── .github/workflows/           backend.yml and frontend.yml, each triggered only by its own folder
└── README.md
```

To clone only one half, use a sparse checkout:

```bash
git clone --filter=blob:none --sparse https://github.com/a7medhamza/Trillix.git Trillix-backend
git -C Trillix-backend sparse-checkout set backend     # or: frontend
```

---

## Backend architecture

The backend follows the **onion architecture**: dependencies point inward, and the core never knows
which database, framework or file system is used.

```
Api ──► Application ──► Domain
 │                        ▲
 └──► Infrastructure ─────┘   (Infrastructure also implements Application ports)
```

| Layer | Contains | References |
|---|---|---|
| **Domain** | Entities (`Product`, `ProductImage`, `Admin`, `AdminRefreshToken`), repository interfaces (`IProductRepository`, `IAdminRepository`, …), `IUnitOfWork` | nothing; no NuGet packages |
| **Application** | Use-case services and their interfaces (`ProductService`, `AdminAuthService`, `RefreshTokenService`), business rules, technical ports (`IImageStorage`, `IPasswordService`, `IJwtAccessTokenService`, `IProductQueries`), `Result` | Domain |
| **Infrastructure** | `AppDbContext` and migrations, repository implementations, `Argon2PasswordService`, `JwtAccessTokenService`, `LocalImageStorage` | Domain, Application |
| **Api** | HTTP endpoints that translate requests to use cases and `Result`s to status codes, JWT bearer setup, dependency injection wiring | Application, Infrastructure (wiring only) |

Rules:

- **Persistence of domain objects** is declared in Domain (repository interfaces) and implemented in Infrastructure.
- **Technical capabilities** that are not domain concepts (hashing, tokens, file storage, read queries) are declared in Application and implemented in Infrastructure.
- **Application never references Infrastructure.** Only `Program.cs` connects the two, through dependency injection.
- Endpoints contain no business logic; they call one Application service and map its `Result`.

### Key design decisions

- **Code First + migrations**: schema versioned in Git.
- **Images on disk, metadata in SQL** behind `IImageStorage` (moves to blob storage for multi-tenancy).
- **Upload validation**: size limit, extension allow-list, magic-byte check.
- **Soft delete**: `IsDeleted` on `BaseEntity`.
- **Optimistic concurrency** on `Product` (`RowVersion`).
- **Money as `decimal(18,2)`**.
- **Passwords hashed with Argon2id**; refresh tokens stored only as SHA-256 hashes and rotated on each use.

---

## Tech stack

**Backend**: .NET 10, ASP.NET Core Minimal APIs, EF Core (Code First) with SQL Server, JWT Bearer
authentication, Argon2 (`Konscious.Security.Cryptography.Argon2`).

**Frontend**: Angular 22 (standalone components, signals), Angular SSR for the storefront, Vitest.

**Planned**: Tailwind CSS + DaisyUI in Angular, FluentValidation, Serilog, Redis caching,
integration tests with Testcontainers, Docker, Azure deployment.

---

## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (or newer)
- SQL Server (LocalDB, Express or Developer)
- EF Core CLI: `dotnet tool install --global dotnet-ef`
- Node.js 24 and npm

### Backend

```bash
cd backend

dotnet user-secrets set "ConnectionStrings:Default" "<your-connection-string>" --project src/Trillix.Api
dotnet user-secrets set "Storage:ImagesPath" "uploads/products"               --project src/Trillix.Api
dotnet user-secrets set "Jwt:SigningKey" "<at-least-32-characters>"          --project src/Trillix.Api

dotnet ef database update --project src/Trillix.Infrastructure --startup-project src/Trillix.Api
dotnet run --project src/Trillix.Api
```

The API listens on `http://localhost:5215`. The legacy static admin UI is still served at
`/Trillix/administration/login.html` until the Angular dashboard replaces it.

**First admin account**: `AdminSeeder` (in Infrastructure) creates one from `SeedAdmin:Email`,
`SeedAdmin:Password` (min 12 characters) and `SeedAdmin:FullName`, but it is **not called at startup
yet**. Until it is wired into `Program.cs`, insert the first admin manually.

New migration:

```bash
dotnet ef migrations add <Name> --project src/Trillix.Infrastructure --startup-project src/Trillix.Api -o Persistence/Migrations
```

Apply schema changes through migrations only, not manual edits in SSMS.

### Frontend

```bash
cd frontend
npm install
npm run start:admin        # http://localhost:4200
npm run start:storefront   # http://localhost:4300
```

`/api` and `/media` are proxied to the backend on port 5215 during development.

---

## API overview

All `/api/admin/*` routes require the **Admin** JWT policy unless noted.

### Auth

| Method | Route | Description |
|---|---|---|
| `POST` | `/api/admin/auth/login` | Email + password → `accessToken`, `refreshToken`, `expiresIn` |
| `POST` | `/api/admin/auth/refresh` | Rotate refresh token |
| `POST` | `/api/admin/auth/logout` | Revoke refresh token |

### Products (admin)

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/admin/products` | List products (with `images[]`), excludes soft-deleted |
| `GET` | `/api/admin/products/{id}` | Single product with images |
| `POST` | `/api/admin/products` | Create product |
| `PUT` | `/api/admin/products/{id}` | Update catalog fields (name, slug, SKU, description, `isActive`, `isDeleted`), not price or stock |
| `PATCH` | `/api/admin/products/{id}/inventory` | Update `price` and `stockQuantity` only |
| `DELETE` | `/api/admin/products/{id}` | Soft delete |
| `POST` | `/api/admin/products/{id}/images` | Upload image (`multipart/form-data`, field `file`, max 5 MB, JPG/PNG/WEBP) |

Static product images: `/media/products/{fileName}`.

These routes are single-tenant today; phase 2 scopes them to the signed-in merchant's tenant.

---

## Learning goals

- Turn business requirements into a system design, and grow a single shop into a multi-tenant SaaS
- Apply the onion architecture with enforced dependency rules
- Handle real commerce and warehouse concerns: tenancy, inventory ledgers, file uploads, auth, order workflows, payments
- Build a server-rendered storefront and a dashboard in Angular
- Apply testing, CI/CD and deployment practices
- Document and manage a project through issues and phased delivery

---

## Author

**Ahmed Hamza Gouissem**: [GitHub](https://github.com/a7medhamza) · [LinkedIn](https://linkedin.com/in/ahmed-hamza-gouissem)
