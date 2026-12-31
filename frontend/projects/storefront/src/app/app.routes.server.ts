import { RenderMode, ServerRoute } from '@angular/ssr';

// Store pages depend on the store and its live catalog, so each request is rendered on the server.
// Keep this list in step with app.routes.ts: any other address gets the not-found page with a real 404.
export const serverRoutes: ServerRoute[] = [
  { path: ':slug', renderMode: RenderMode.Server },
  { path: ':slug/p/:productSlug', renderMode: RenderMode.Server },
  { path: ':slug/basket', renderMode: RenderMode.Server },
  { path: ':slug/checkout', renderMode: RenderMode.Server },
  { path: ':slug/orders/:token', renderMode: RenderMode.Server },
  { path: '**', renderMode: RenderMode.Server, status: 404 },
];
