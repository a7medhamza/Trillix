# Trillix

**Trillix is a multi-tenant shop platform for small businesses.** Each business (a *tenant*) gets its own online
shop and its own administration, on one shared platform: it manages its products, stock, orders and staff, and
follows its sales on a dashboard.

It is a learning and portfolio project. Its purpose is to practise **system and platform design** and to
**manage a project from A to Z**: analysing requirements, designing the architecture, planning the work,
implementing, testing and shipping it.

**Contents:** [What it does](#what-it-does) · [Roadmap](#roadmap) · [Architecture](#architecture) ·
[Getting started](#getting-started) · [Tests](#tests) · [Database changes](#database-changes) ·
[Deployment](#deployment) · [API](#api-overview)

---

## What it does

| Who | Where | What they can do today |
|---|---|---|
| **Platform operator** (SuperAdmin) | `merchant-admin`, `/login` | Create, edit, deactivate and delete stores; set their logo, also used as the shop's favicon; enter any store to work inside it |
| **Store staff** (Admin) | `merchant-admin`, `/{store}` | Dashboard, products and photos, stock, orders, staff accounts |
| **Shopper** (no account) | `storefront`, `/{store}` | Browse and search products, fill a basket, order as a guest, follow the order from a private link |

- **Dashboard**: sales and orders of the last 30 days, orders to confirm or ship, low and missing stock, latest orders.
- **Products**: price, stock, description, and 1 to 10 photos with a main one. A product can be taken off sale without deleting it.
- **Basket**: kept in the browser, per store. It flags products whose stock no longer covers the quantity.
- **Checkout**: guest checkout, paid on delivery. The stock goes down when the order is placed.
- **Order tracking**: the customer gets a private link, on screen and by email, to follow, confirm or cancel the order and correct its address.
- **Staff accounts**: a new member receives a link by email and chooses their own password.

### Order lifecycle

```
New ──► Confirmed ──► Shipped ──► Delivered
 │          │            │
 └──────────┴────────────┴──► Cancelled      (the stock goes back)
```

| Action | Store staff | Customer, from the tracking link |
|---|---|---|
| Confirm | While New | While New |
| Change the delivery address | No | While New |
| Mark shipped, then delivered | Yes | No |
| Cancel | Until it is delivered; cancelling a shipped order records a return | Until it ships |

Delivered and Cancelled are final.

---

## Roadmap

| Area | Built | Still to come |
|---|---|---|
| **Foundations** | One repository, onion architecture, Angular workspace, CI, unit and integration tests | |
| **Tenancy and identity** | Stores, separated data, staff accounts, activation by email, impersonation | Merchants signing up by themselves, more staff roles |
| **Catalog and stock** | Products, photos, stock quantity | Variants, history of stock movements, warehouse locations |
| **Storefront and orders** | Server-rendered shop, basket, guest checkout, order tracking, emails | Shopper accounts with emailed codes and Google sign-in, a subdomain per store, themes |
| **Dashboard** | Sales, orders and stock figures | Best sellers |
| **Payments and billing** | Payment on delivery | Online payments, Trillix subscription plans |
| **Production** | Deployment settings (see [Deployment](#deployment)) | First deployment, monitoring, backups |

The business requirements live in this repository's **[Issues](../../issues)**, labelled `area:backend` or
`area:frontend`. Each issue is the specification for a piece of work.

---

## Architecture

One repository holding two halves that build and test on their own. They share only the HTTP API.

```
Trillix/
├── backend/                     .NET solution (open backend/Trillix.slnx)
│   ├── src/
│   │   ├── Trillix.Domain/          Entities, repository interfaces, IUnitOfWork
│   │   ├── Trillix.Application/     Use cases, business rules, technical ports
│   │   ├── Trillix.Infrastructure/  EF Core, repositories, Argon2, JWT, SMTP, photo storage
│   │   ├── Trillix.Api/             Minimal API endpoints, authentication, wiring
│   │   └── Trillix.Migration/       Console app that applies the SQL scripts in Scripts/
│   └── tests/
│       ├── Trillix.UnitTests/         Business rules, no database
│       └── Trillix.IntegrationTests/  The real API on a throwaway SQL Server database
├── frontend/                    Angular workspace (open frontend/ in your editor)
│   └── projects/
│       ├── merchant-admin/          Platform console and store administration (browser app)
│       ├── storefront/              Public shops (server-side rendering)
│       └── api-client/              Placeholder for a shared API client, not used yet
└── .github/workflows/           backend.yml and frontend.yml test their own folder; deploy.yml is started by hand
```

### Tech stack

- **Backend**: .NET 10, ASP.NET Core Minimal APIs, EF Core 10 with SQL Server, JWT bearer authentication, Argon2id, MailKit, xUnit v3.
- **Frontend**: Angular 22 (standalone components, signals), Angular SSR on Express, SCSS, Vitest.

### Onion architecture

Dependencies point inward: the core never knows which database, framework or file system is used.

```
Api ──► Application ──► Domain
 │                        ▲
 └──► Infrastructure ─────┘   (Infrastructure also implements Application ports)
```

| Layer | Contains | References |
|---|---|---|
| **Domain** | Entities (`Tenant`, `Staff`, `Product`, `Order`, …), the order status flow, repository interfaces, `IUnitOfWork` | Nothing, no NuGet packages |
| **Application** | Use-case services (`ProductService`, `OrderService`, `StaffService`, …), email texts, ports (`IImageStorage`, `IPasswordService`, `IEmailSender`, the read queries), `Result` | Domain |
| **Infrastructure** | `AppDbContext`, repositories, read queries, `Argon2PasswordService`, `JwtAccessTokenService`, `SmtpEmailSender`, `LocalImageStorage` | Domain, Application |
| **Api** | Endpoints, sign-in policies, rate limits, dependency injection | Application, Infrastructure (wiring only) |

Endpoints contain no business logic: they call Application and turn its `Result` into a status code.
Every error uses the ProblemDetails format.

### Key design decisions

- **Store separation**: the store comes from the caller's token, never from the request. Another store's data answers 404.
- **No overselling**: orders of the same store are placed and changed one at a time, under a per-store database lock.
- **The price seen is the price paid**: if a price changed since the shopper saw it, the order is refused instead of charged differently.
- **Two people editing one product**: the second save is refused (`RowVersion`), not silently lost.
- **Soft delete**: deleted rows are hidden, never physically removed.
- **Passwords** are hashed with Argon2id. Refresh tokens, activation links and tracking links are stored only as SHA-256 hashes, and refresh tokens change on each use.
- **Emails never break a request**: they are sent after the data is saved, within 10 seconds. A failure comes back as `emailSent: false` and the apps show a warning.
- **Tracking pages show no name, address or phone number**, because links get forwarded.
- **Photo uploads** are checked by size, extension and real file content. Files are on disk, behind `IImageStorage`.
- **SQL scripts, versioned in Git**, make every schema change (see [Database changes](#database-changes)).

---

## Getting started

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), SQL Server (LocalDB, Express or Developer),
and Node.js 24 with npm.

### 1. Backend

```bash
cd backend

dotnet user-secrets set "ConnectionStrings:Default" "<your-connection-string>" --project src/Trillix.Api
dotnet user-secrets set "Storage:ImagesPath" "uploads/products"               --project src/Trillix.Api
dotnet user-secrets set "Jwt:SigningKey" "<at-least-32-characters>"          --project src/Trillix.Api
dotnet user-secrets set "SeedSuperAdmin:Email" "<email>"                     --project src/Trillix.Api
dotnet user-secrets set "SeedSuperAdmin:Password" "<at-least-12-characters>" --project src/Trillix.Api
dotnet user-secrets set "SeedSuperAdmin:FullName" "<name>"                   --project src/Trillix.Api

dotnet run --project src/Trillix.Migration     # creates the database, its tables and the first SuperAdmin
dotnet run --project src/Trillix.Api           # http://localhost:5215
```

Run `Trillix.Migration` again after each pull that brings new scripts.

### 2. Frontend

```bash
cd frontend
npm install
npm run start:admin        # http://localhost:4200
npm run start:storefront   # http://localhost:4300/{store}
```

`/api` and `/media` are forwarded to the API on port 5215 during development.

### 3. Your first store

1. Sign in at `http://localhost:4200/login` with the SuperAdmin account.
2. Create a store, then click **Enter**.
3. Add a product. The shop is at `http://localhost:4300/{store}`.

### 4. Emails (optional)

Without these settings the app still works: it logs a warning and says the email could not be sent. To see the emails
without sending any, run a local test inbox such as [smtp4dev](https://github.com/rnwood/smtp4dev) on port 2525:

```bash
cd backend
dotnet user-secrets set "Email:Host" "localhost"                       --project src/Trillix.Api
dotnet user-secrets set "Email:Port" "2525"                            --project src/Trillix.Api
dotnet user-secrets set "Email:From" "no-reply@trillix.test"           --project src/Trillix.Api
dotnet user-secrets set "Email:StorefrontUrl" "http://localhost:4300"  --project src/Trillix.Api
dotnet user-secrets set "Email:AdminUrl" "http://localhost:4200"       --project src/Trillix.Api
```

`Host`, `From`, `StorefrontUrl` and `AdminUrl` are all required. For a real provider, also set `Email:UserName` and
`Email:Password`; the connection is then always encrypted, or the email is not sent. Restart the API after a change.

**Keep secrets in user secrets or environment variables, never in an `appsettings` file**: those files are in Git.

---

## Tests

From `backend/`, where `global.json` selects the test runner:

```bash
dotnet test --project tests/Trillix.UnitTests          # business rules: seconds, no database
dotnet test --project tests/Trillix.IntegrationTests   # the real API on a real database
dotnet test --solution Trillix.slnx                    # both
```

From `frontend/`:

```bash
npm run test:all
```

GitHub runs the build and the tests of a half when a pull request or a merge to `master` changes it.

The integration tests create a `TrillixTests_…` database and drop it at the end; they never use your own database,
photo folder or email settings. They expect SQL Server Express (`.\SQLEXPRESS`) with Windows sign-in; for another server,
set `TRILLIX_TEST_SQL` to a connection string without a database. Stop a locally running API first, because it locks
the files being built. A run that is killed can leave its database behind; it is safe to drop.

---

## Database changes

Every schema change is a new `.sql` file in `backend/src/Trillix.Migration/Scripts/`, named
`yyyyMMddHHmmss_Description.sql`. From `backend/`:

```powershell
New-Item "src/Trillix.Migration/Scripts/$(Get-Date -Format yyyyMMddHHmmss)_AddSomething.sql"
```

- Scripts run in name order, **once per database**. Each one is recorded in `dbo.MigrationHistory` in its own
  transaction: a failing script is rolled back completely and stops the run with exit code 1.
- **Never edit or rename a script that has been applied anywhere.** Fix it with a new one.
- Separate batches with `GO` on its own line, as in SSMS. Guard seed data with `IF NOT EXISTS`.
- Keep the EF Core model (`AppDbContext`) in step with the scripts. Do not use `dotnet ef` migrations: their snapshot
  stops at the first version, before orders existed.
- Each run saves its output in `src/Trillix.Migration/Logs/`, or next to the exe on a server.
- The first SuperAdmin is created in code, because its password must be hashed. If the `SeedSuperAdmin` settings are
  missing, the run ends with exit code 1 and tries again next time.

---

## Deployment

After the first deployment by hand, new versions go online from a button on GitHub: see [Deploying a new version](#deploying-a-new-version).

There are four parts: a SQL Server database, the API (.NET 10), the storefront (a Node.js 24 server) and the admin app
(static files). Both apps call the API on their own address (`/api`, `/media`), so something must forward those paths to it.

Run **one instance** of the API: photos are on its disk and the rate limits are in its memory.

### 1. Build

```bash
cd backend
dotnet publish src/Trillix.Migration -c Release -o publish/migration
dotnet publish src/Trillix.Api -c Release -o publish/api

cd ../frontend
npm ci
npm run build:all     # dist/merchant-admin/browser and dist/storefront
```

`appsettings.Development.json` is left out of both `publish` folders, and user secrets are only read in development, so a
release never contains a developer's own settings.

### 2. Settings

| Where | Setting | Why |
|---|---|---|
| Migration, API | `ConnectionStrings__Default` | The database |
| Migration, first run | `SeedSuperAdmin__Email`, `SeedSuperAdmin__Password` (12+ characters), `SeedSuperAdmin__FullName` | Creates the first account. Remove them afterwards |
| API | `Jwt__SigningKey` (32+ random characters) | Signs every login. The API refuses to start without it |
| API | `Storage__ImagesPath` | A folder for product photos that survives restarts and new deployments |
| API | `Email__Host`, `Email__Port` (587 by default), `Email__UserName`, `Email__Password`, `Email__From`, `Email__FromName` | Your email provider |
| API | `Email__StorefrontUrl`, `Email__AdminUrl` (for example `https://shop.example.com`) | Where the links in the emails lead. No email is sent without them |
| API | `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` | Behind a proxy, limits orders and logins per visitor instead of for everyone together. If the API can also be reached directly, a caller can fake the header and avoid these limits |
| API | `RateLimits__OrdersPerMinute`, `RateLimits__LoginsPerMinute` | Optional, per address; both default to 10 |
| Storefront | `NG_ALLOWED_HOSTS` (for example `shop.example.com`) | Other host names get a 400 answer |
| Storefront | `API_URL` (for example `https://api.example.com`) | Forwards `/api` and `/media` to the API |
| Storefront | `PORT` | 4000 by default |
| Admin host | Forward `/api/*` and `/media/*` to the API | It has no server of its own |
| Admin host | Serve `index.html` for every other unknown path | Pages such as `/{store}/orders` exist only in the browser |

### 3. Start, in this order

1. **Database**: run `Trillix.Migration` with the settings above. Do this on every release, before the new API starts.
2. **API**: run `Trillix.Api` from its own folder.
3. **Storefront**, from `frontend/`:

   ```bash
   NG_ALLOWED_HOSTS=shop.example.com API_URL=https://api.example.com PORT=4000 node dist/storefront/server/server.mjs
   ```

4. **Admin app**: upload `dist/merchant-admin/browser` to a static host.

Then sign in, edit and delete a product, invite a staff member and place a test order, to check that both emails arrive.

### Example: MonsterASP.NET and Render

The API and its database on [MonsterASP.NET](https://www.monsterasp.net/), both apps on [Render](https://render.com/).

**1. Database.** Create it in the MonsterASP.NET panel, turn on *Remote access* for its user, then run the migration from
your PC, from `backend/`, with the *public* server name:

```powershell
$env:ConnectionStrings__Default = "<public connection string>"
$env:SeedSuperAdmin__Email = "<email>"
$env:SeedSuperAdmin__Password = "<a new password, 12+ characters>"
$env:SeedSuperAdmin__FullName = "<name>"
publish/migration/Trillix.Migration.exe
```

Close that terminal afterwards, so that nothing else uses the live database by mistake.

**2. API.** Upload the content of `publish/api` to `wwwroot`. Its `web.config` already allows large photo uploads and the
`PUT` and `DELETE` requests that IIS can block. Add the API settings above under *Scripting > Environment variables*, with:

- `ASPNETCORE_ENVIRONMENT` = `Production`
- `Storage__ImagesPath` = `../private/products`, a folder that deployments never overwrite
- `ASPNETCORE_FORWARDEDHEADERS_ENABLED` = `true`

Turn on HTTPS before using a real password.

**3. Render.** Both services use the root directory `frontend`. The Node.js version comes from `package.json`.

| | Storefront (Web Service) | Admin (Static Site) |
|---|---|---|
| Build command | `npm ci && npx ng build storefront` | `npm ci && npx ng build merchant-admin` |
| Start command / publish directory | `node dist/storefront/server/server.mjs` | `dist/merchant-admin/browser` |
| Settings | `API_URL`, `NG_ALLOWED_HOSTS` (the `onrender.com` name, without `https://`) | Three *rewrite* rules, in this order: `/api/*` → `https://<api>/api/*`, `/media/*` → `https://<api>/media/*`, `/*` → `/index.html` |

**4. Links in emails.** Set `Email__StorefrontUrl` and `Email__AdminUrl` to the two Render addresses and restart the API.

### Deploying a new version

Merging to `master` only runs the tests. To put it online, open *Actions > deploy > Run workflow* on GitHub, and choose
*everything*, *backend* or *frontend*.

1. It refuses if the latest tests on `master` did not pass.
2. **Backend**: it applies the new SQL scripts, uploads the API with Web Deploy, and checks that it answers. A failed
   script stops it before the upload. The API is offline during the upload: IIS can't replace the files of a running one.
3. **Frontend**: it starts both Render deployments. Render then builds the apps; follow them on its dashboard.

It needs, under *Settings > Secrets and variables > Actions* on GitHub:

| Kind | Name | Value |
|---|---|---|
| Secret | `DATABASE_CONNECTION` | The *public* connection string, with *Remote access* enabled on the database |
| Secret | `WEBDEPLOY_SITE` | The site's name on its *Deploy* page in MonsterASP.NET, such as `site1234`, with *WebDeploy* enabled |
| Secret | `WEBDEPLOY_PASSWORD` | The Web Deploy password on the same page |
| Secret | `RENDER_SHOP_HOOK`, `RENDER_ADMIN_HOOK` | Each Render service's *Settings > Deploy Hook* address |
| Variable | `API_URL` | The API's address, such as `https://example.runasp.net`, without a `/` at the end |

On Render, set *Settings > Auto-Deploy* to *Off* for both services, or they also deploy on every merge.

The scripts run while the old API is still online, so a script must not remove or rename something the old version uses.
Do that in a later release.

---

## API overview

### Sign-in (public)

| Method | Route | Description |
|---|---|---|
| `POST` | `/api/admin/auth/login` | Email and password, plus `tenantSlug` for a store → `accessToken`, `refreshToken`, `expiresIn` |
| `POST` | `/api/admin/auth/activate` | `token` from the invitation email and a `password` (12+ characters). Works once, for 48 hours |
| `POST` | `/api/admin/auth/refresh` | Replaces the refresh token and gives a new access token |
| `POST` | `/api/admin/auth/logout` | Revokes the refresh token |

A login without `tenantSlug` is for SuperAdmins. A login with it accepts that store's active staff, while the store is
active, and SuperAdmins.

### Shop (public)

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/stores/{slug}` | The store's name and logo |
| `GET` | `/api/stores/{slug}/products` | Products on sale. `search`, `page`, `pageSize` (24 by default, 100 at most) |
| `GET` | `/api/stores/{slug}/products/{productSlug}` | One product with its photos |
| `POST` | `/api/stores/{slug}/orders` | Places an order → `number`, `total`, `trackingToken`, `emailSent` |
| `GET` | `/api/stores/{slug}/orders/{token}` | Status, products, total and `canCancel` |
| `PUT` | `/api/stores/{slug}/orders/{token}/address` | Replaces the delivery address (`shippingAddress`) while the order is New |
| `POST` | `/api/stores/{slug}/orders/{token}/confirm` | Confirms a New order |
| `POST` | `/api/stores/{slug}/orders/{token}/cancel` | Cancels until the order ships, and puts the stock back |

The tracking token is the only key to an order. A change that the order's status no longer allows answers 409.
Photos and logos are served at `/media/products/{fileName}`.

### Platform (SuperAdmin, outside any store)

| Method | Route | Description |
|---|---|---|
| `GET` `POST` | `/api/platform/tenants` | List and create stores |
| `PUT` `DELETE` | `/api/platform/tenants/{id}` | Change or delete a store |
| `PUT` `DELETE` | `/api/platform/tenants/{id}/logo` | Set (`image`: JPG, PNG or WEBP, 1 MB) or remove the store's logo |
| `POST` | `/api/platform/tenants/{id}/enter` | Tokens to work inside that store. Changes are still recorded under the SuperAdmin's own name |

The slugs `login`, `tenants`, `api`, `media`, `admin` and `platform` are reserved.

### Store administration (a token for that store)

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/tenant` | The current store |
| `GET` | `/api/tenant/dashboard` | The dashboard's figures |
| `GET` | `/api/tenant/orders`, `/api/tenant/orders/{id}` | Orders; one order with its customer, products and `nextStatuses` |
| `PUT` | `/api/tenant/orders/{id}/status` | Moves the order (`status`) along its [lifecycle](#order-lifecycle) |
| `GET` | `/api/tenant/products`, `/api/tenant/products/{id}` | Products; one product with its photos and `rowVersion` |
| `POST` | `/api/tenant/products` | Creates one (`multipart/form-data`): `name`, `sku`, `price`, `stockQuantity`, `description`, `isActive` (true by default) and 1 to 10 `images`, the first being the main one |
| `PUT` | `/api/tenant/products/{id}` | Changes the same fields except photos (JSON, with the `rowVersion` that was read). The shop link stays the same |
| `DELETE` | `/api/tenant/products/{id}` | Deletes it. Its SKU stays taken |
| `POST` | `/api/tenant/products/{id}/images` | Adds photos (`images`): JPG, PNG or WEBP, 5 MB each, 10 per product |
| `DELETE` | `/api/tenant/products/{id}/images/{imageId}` | Deletes a photo; 409 for the last one |
| `PUT` | `/api/tenant/products/{id}/images/{imageId}/primary` | Makes it the main photo |
| `GET` `POST` | `/api/tenant/staff` | List and invite staff. Inviting takes a name and an email → `{ staff, emailSent }` |
| `POST` | `/api/tenant/staff/{id}/invite` | Sends a new activation link; older ones stop working |
| `PUT` `DELETE` | `/api/tenant/staff/{id}` | Change or delete a member. An empty password keeps the current one. Nobody can deactivate or delete themselves |

---

## Author

**Ahmed Hamza Gouissem**: [GitHub](https://github.com/a7medhamza) · [LinkedIn](https://linkedin.com/in/ahmed-hamza-gouissem)
