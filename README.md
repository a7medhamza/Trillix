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
│   ├── src/
│   │   ├── Trillix.Domain/          Entities, repository interfaces, IUnitOfWork
│   │   ├── Trillix.Application/     Use-case services, ports, results
│   │   ├── Trillix.Infrastructure/  EF Core, migrations, repositories, Argon2, JWT, file storage
│   │   ├── Trillix.Api/             Minimal API endpoints, authentication, composition root
│   │   └── Trillix.Migration/       Console app that applies the SQL scripts in Scripts/ (schema + seed data)
│   └── tests/
│       ├── Trillix.UnitTests/         Business rules, no database
│       └── Trillix.IntegrationTests/  The real API on a throwaway SQL Server database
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

- **SQL scripts, versioned in Git**: every schema change and seed runs through `Trillix.Migration`, which records each applied script in `dbo.MigrationHistory`.
- **Images on disk, metadata in SQL** behind `IImageStorage` (moves to blob storage for multi-tenancy).
- **Upload validation**: size limit, extension allow-list, magic-byte check.
- **Soft delete**: `IsDeleted` on `BaseEntity`. A global query filter hides deleted rows (`IgnoreQueryFilters()` to see them), and `AppDbContext.SaveChanges` turns every `Remove()` into an update that sets `IsDeleted`, so rows are never physically deleted.
- **Optimistic concurrency** on `Product` (`RowVersion`).
- **Money as `decimal(18,2)`**.
- **Passwords hashed with Argon2id**; refresh tokens stored only as SHA-256 hashes and rotated on each use.
- **Emails are sent during the request, after the data is saved** (`IEmailSender`): a failed email never fails or undoes the work, it comes back as `emailSent: false` and the apps show a warning. The limit is 10 seconds.
- **Links sent by email** (staff activation, order tracking) carry a random token, stored only as a SHA-256 hash.

---

## Tech stack

**Backend**: .NET 10, ASP.NET Core Minimal APIs, EF Core (Code First) with SQL Server, JWT Bearer
authentication, Argon2 (`Konscious.Security.Cryptography.Argon2`), MailKit (SMTP), xUnit v3.

**Frontend**: Angular 22 (standalone components, signals), Angular SSR for the storefront, Vitest.

**Planned**: Tailwind CSS + DaisyUI in Angular, FluentValidation, Serilog, Redis caching,
Docker, Azure deployment.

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
dotnet user-secrets set "SeedSuperAdmin:Email" "<email>"                     --project src/Trillix.Api
dotnet user-secrets set "SeedSuperAdmin:Password" "<at-least-12-characters>" --project src/Trillix.Api
dotnet user-secrets set "SeedSuperAdmin:FullName" "<name>"                   --project src/Trillix.Api

dotnet run --project src/Trillix.Migration     # creates the database if needed, applies new scripts, seeds the SuperAdmin
dotnet run --project src/Trillix.Api
```

The API listens on `http://localhost:5215`. The admin UI is the Angular `merchant-admin` app (see Frontend).

**First admin account**: on its first successful run, `Trillix.Migration` calls `SuperAdminSeeder`
(in Infrastructure), which creates the SuperAdmin from `SeedSuperAdmin:Email`, `SeedSuperAdmin:Password`
(min 12 characters) and `SeedSuperAdmin:FullName` when no staff exists yet. It is then recorded as
`SeedSuperAdmin` in `dbo.MigrationHistory` and never runs again on that database. If the settings are
missing, the run fails with exit code 1 and the seed is retried on the next run.

### Emails

Staff activation links and order confirmations go out by SMTP. Without these settings the app still works: it logs a
warning, and the apps say that the email could not be sent. To see the emails on your PC without sending any, run a
local test inbox such as [smtp4dev](https://github.com/rnwood/smtp4dev) on port 2525:

```bash
dotnet user-secrets set "Email:Host" "localhost"                       --project src/Trillix.Api
dotnet user-secrets set "Email:Port" "2525"                            --project src/Trillix.Api
dotnet user-secrets set "Email:From" "no-reply@trillix.test"           --project src/Trillix.Api
dotnet user-secrets set "Email:StorefrontUrl" "http://localhost:4300"  --project src/Trillix.Api
dotnet user-secrets set "Email:AdminUrl" "http://localhost:4200"       --project src/Trillix.Api
```

For a real provider, also set `Email:UserName` and `Email:Password`, in user secrets or environment variables only,
never in an `appsettings` file. The connection is then always encrypted, or the email is not sent.

### Database changes (`Trillix.Migration`)

Every schema change and every data seed is a new `.sql` file in `backend/src/Trillix.Migration/Scripts/`,
named `yyyyMMddHHmmss_Description.sql` (the current date and time, then what it does):

```powershell
New-Item "src/Trillix.Migration/Scripts/$(Get-Date -Format yyyyMMddHHmmss)_AddOrdersTable.sql"
```

- Scripts run in name order. Each one runs **once per database**: the runner records it in
  `dbo.MigrationHistory` (script name, date, SQL login) in the same transaction as the script itself,
  so a failing script is rolled back completely and stops the run with exit code 1.
- Each run prints what it reads from the history table, which scripts it will execute, the result of
  each one (with the failing line of the script) and a summary. The same output is saved as a snapshot in
  `Logs/yyyyMMddHHmmss_Succeeded.log` or `_Failed.log`: in `src/Trillix.Migration/Logs/` when run from
  source, next to the exe when deployed.
- **Never edit or rename a script that has been applied anywhere.** Fix it with a new script.
- Separate batches with `GO` on its own line, as in SSMS.
- Seed data goes in scripts too; guard it with `IF NOT EXISTS` so it is safe on databases that already hold the data.
  The first SuperAdmin is the exception: its password must be hashed with Argon2, so the runner seeds it
  in code once (see *First admin account*).
- Keep the EF Core model (`AppDbContext`) in step with the scripts. To get the SQL for a model change,
  you can add an EF migration and run `dotnet ef migrations script <Previous> <New>`, then save the output as a script.

On each server, deploy by publishing the runner and running it with that server's connection string.
The scripts are built into the exe, so nothing else needs to be copied:

```powershell
dotnet publish src/Trillix.Migration -c Release -o publish/migration
```
```powershell
publish/migration/Trillix.Migration.exe --ConnectionStrings:Default "<server connection string>"
```

The runner reads the same settings as `Trillix.Api`: the API's `appsettings.json` and
`appsettings.{Environment}.json` are copied next to the exe at build time, then the API's user secrets,
environment variables (for example `ConnectionStrings__Default`) and command-line arguments override them.

Apply schema changes through scripts only, not manual edits in SSMS.

### Tests

Run them from `backend/`, where `global.json` selects the test runner:

```bash
dotnet test --project tests/Trillix.UnitTests          # business rules: seconds, no database
dotnet test --project tests/Trillix.IntegrationTests   # the real API on a real database
dotnet test --solution Trillix.slnx                    # both, as GitHub does when a pull request changes backend/
```

The integration tests create a `TrillixTests_…` database with the migration scripts and drop it at the end. They
never read your user secrets' database or photo folder. They use SQL Server Express (`.\SQLEXPRESS`) with Windows
sign-in; for another server, set `TRILLIX_TEST_SQL` to a connection string without a database. Stop a locally
running API first: it locks the files being built. A run that is killed can leave its database behind; it is safe to drop.

### Frontend

```bash
cd frontend
npm install
npm run start:admin        # http://localhost:4200
npm run start:storefront   # http://localhost:4300
```

`/api` and `/media` are proxied to the backend on port 5215 during development.

### Deployment settings

Both apps call the API on their own origin (`/api`, `/media`), so in production something must forward those
paths to `Trillix.Api`: a rewrite on the host (Vercel, Azure Static Web Apps), or the storefront server itself.

| Where | Setting | Why |
|---|---|---|
| API | `Jwt__SigningKey` (32+ random characters) | Signs every login. The API refuses to start without it. |
| API | `ConnectionStrings__Default`, `Storage__ImagesPath` | Database, and a folder that survives restarts for product photos. |
| API | `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` | Behind a proxy, takes the caller's address from `X-Forwarded-For`, so order and login limits are per shopper, not shared. Only set it when the API can be reached through the proxy alone: a caller who reaches it directly could fake the header. |
| API | `RateLimits__OrdersPerMinute`, `RateLimits__LoginsPerMinute` | Optional, per address; both default to 10. |
| API | `Email__Host`, `Email__Port` (587 by default), `Email__UserName`, `Email__Password`, `Email__From`, `Email__FromName` | Your email provider's SMTP settings. |
| API | `Email__StorefrontUrl`, `Email__AdminUrl` (for example `https://shop.example.com`) | Where the links in the emails lead. |
| Storefront server | `NG_ALLOWED_HOSTS` (for example `shop.example.com`) | Angular SSR only serves host names it knows; others get 400. `localhost` is allowed in `angular.json`. |
| Storefront server | `API_URL` (for example `https://api.example.com`) | Renders pages by calling the API directly, and forwards the browser's `/api` and `/media` calls to it. Leave unset if the host already rewrites them. |
| Admin app | rewrite `/api/*` and `/media/*` to the API | It is static files, with no server of its own. |

```bash
npm run build:all
NG_ALLOWED_HOSTS=shop.example.com API_URL=https://api.example.com PORT=4000 node dist/storefront/server/server.mjs
```

---

## API overview

Auth routes are public; every other route needs a JWT and the policy noted with it.

### Auth

| Method | Route | Description |
|---|---|---|
| `POST` | `/api/admin/auth/login` | Email + password (+ optional `tenantSlug`) → `accessToken`, `refreshToken`, `expiresIn` |
| `POST` | `/api/admin/auth/activate` | `token` from the invitation email + `password` (min 12 characters) → the account can sign in. One use, 48 hours |
| `POST` | `/api/admin/auth/refresh` | Rotate refresh token (keeps the session's tenant) |
| `POST` | `/api/admin/auth/logout` | Revoke refresh token |

### Tenants and impersonation

| Method | Route | Description |
|---|---|---|
| `GET` / `POST` / `PUT` / `DELETE` | `/api/platform/tenants[/{id}]` | Manage tenants (**SuperAdmin** policy: a platform token, not one inside a tenant) |
| `POST` | `/api/platform/tenants/{id}/enter` | Impersonation: tokens for the SuperAdmin to work inside the tenant |
| `GET` | `/api/tenant` | The tenant the caller's token works in (**Tenant** policy) |
| `GET` / `POST` / `PUT` / `DELETE` | `/api/tenant/staff[/{id}]` | That tenant's staff (**Tenant** policy). Create takes a name and email, emails a link to choose a password, and answers `{ staff, emailSent }`. On update, an empty password keeps the current one. Nobody can deactivate or delete themselves |
| `POST` | `/api/tenant/staff/{id}/invite` | Sends a new activation link to a member who has not chosen a password; older links stop working |

- **Platform console** (`/login`, `/tenants` in merchant-admin): SuperAdmins only. Login without `tenantSlug`.
- **Tenant administration** (`/{slug}`, login at `/{slug}/login`): login with `tenantSlug` accepts that tenant's active staff (while the tenant is active) and SuperAdmins. The token carries `tenant_id` and `tenant_slug` claims.
- **Impersonation**: the *Enter* button in the tenant table. The token keeps the SuperAdmin's own `sub`, so everything he does is recorded under his name. The admin app keeps the platform token aside for *Back to platform*; a tenant token can never call the platform routes.
- Slugs `login`, `tenants`, `api`, `media`, `admin` and `platform` are reserved because the admin app serves tenants at `/{slug}`.

### Products (**Tenant** policy)

The catalog of the tenant in the caller's token. SKU and slug are unique per tenant; another tenant's product answers 404.

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/tenant/products` | List products (with `images[]`), excludes soft-deleted |
| `GET` | `/api/tenant/products/{id}` | Single product with images, description, `lastChangedAt` and `lastChangedBy` |
| `POST` | `/api/tenant/products` | Create (`multipart/form-data`): `name`, `sku`, `price`, `stockQuantity`, `description`, `isActive`, and 1 to 10 `images`. The first photo is the main one. The slug is made from the name |
| `PUT` | `/api/tenant/products/{id}` | Update the same fields (JSON, with the `rowVersion` read from GET). The slug is kept, so storefront links stay stable |
| `DELETE` | `/api/tenant/products/{id}` | Soft delete (its SKU stays taken) |
| `POST` | `/api/tenant/products/{id}/images` | Add photos (`multipart/form-data`, field `images`, one or more, max 5 MB each, JPG/PNG/WEBP, 10 per product). Answers with the photos |
| `DELETE` | `/api/tenant/products/{id}/images/{imageId}` | Delete a photo; 409 for the last one. If it was the main photo, the next one becomes main |
| `PUT` | `/api/tenant/products/{id}/images/{imageId}/primary` | Make this the main photo, shown first to shoppers |

Static product images: `/media/products/{fileName}`.

### Order tracking (public)

`POST /api/stores/{slug}/orders` answers `number`, `total`, `trackingToken` and `emailSent`. The token is the only key to these routes:

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/stores/{slug}/orders/{token}` | Status, products, total and `canCancel`. No name, address or phone number |
| `PUT` | `/api/stores/{slug}/orders/{token}/address` | The customer replaces the delivery address (`shippingAddress`) while the order is New. 409 after that |
| `POST` | `/api/stores/{slug}/orders/{token}/confirm` | The customer confirms a New order, as staff can. 409 once it is shipped, delivered or cancelled |
| `POST` | `/api/stores/{slug}/orders/{token}/cancel` | The customer cancels, and the stock goes back. 409 once the order has shipped |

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
