# Trillix frontend

Angular 22 workspace with three projects:

| Project | Type | Purpose | Dev URL |
|---|---|---|---|
| `merchant-admin` | Application (browser only) | Merchant dashboard: catalog, inventory, orders, KPIs | http://localhost:4200 |
| `storefront` | Application (server-side rendering) | Public shop pages generated for each merchant | http://localhost:4300 |
| `api-client` | Library | Typed client for the backend API, shared by both apps | — |

## Commands

```bash
npm install
npm run start:admin        # merchant dashboard
npm run start:storefront   # storefront
npm run build:all
npm run test:all
```

In development, `/api` and `/media` are proxied to the backend at `http://localhost:5215`
(see `proxy.conf.json`), so start the API first: `dotnet run --project ../backend/src/Trillix.Api`.
