import { FetchBackend, HttpRequest } from '@angular/common/http';
import { ApplicationConfig, Injectable, mergeApplicationConfig } from '@angular/core';
import { provideServerRendering, withRoutes } from '@angular/ssr';
import { appConfig } from './app.config';
import { serverRoutes } from './app.routes.server';

/**
 * While rendering, call the API straight at API_URL instead of going out to the page's own public address and back.
 * Done in the backend, after the transfer cache, so the cache key stays "/api/…" and the browser reuses the response.
 * Unset (dev): relative calls go to the page's origin, where the dev proxy forwards them.
 */
@Injectable()
class ApiFetchBackend extends FetchBackend {
  private readonly apiUrl = (process.env['API_URL'] ?? '').replace(/\/$/, '');

  override handle(req: HttpRequest<unknown>) {
    // Angular has already made "/api/…" absolute against the page's address; the app calls no other /api.
    const url = new URL(req.url, 'http://page');
    return super.handle(
      this.apiUrl && url.pathname.startsWith('/api/') ? req.clone({ url: this.apiUrl + url.pathname + url.search }) : req,
    );
  }
}

const serverConfig: ApplicationConfig = {
  providers: [provideServerRendering(withRoutes(serverRoutes)), { provide: FetchBackend, useClass: ApiFetchBackend }],
};

export const config = mergeApplicationConfig(appConfig, serverConfig);
