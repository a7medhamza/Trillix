import {
  AngularNodeAppEngine,
  createNodeRequestHandler,
  isMainModule,
  writeResponseToNodeResponse,
} from '@angular/ssr/node';
import express from 'express';
import { join } from 'node:path';
import { Readable } from 'node:stream';
import { forwardedFor } from './forwarded-for';

const browserDistFolder = join(import.meta.dirname, '../browser');

const app = express();
const angularApp = new AngularNodeAppEngine();

/**
 * The page calls the API on its own origin (/api, /media), as the dev proxy does. Set API_URL (e.g.
 * https://api.example.com) to forward those here; leave it unset when the host already rewrites them to the API.
 */
const apiUrl = process.env['API_URL'];
if (apiUrl) {
  // Hop-by-hop headers belong to each connection; fetch sets its own length and decodes compressed bodies.
  const skip = new Set(['host', 'connection', 'keep-alive', 'transfer-encoding', 'content-length', 'content-encoding']);
  app.use(['/api', '/media'], async (req, res, next) => {
    try {
      const headers = new Headers();
      for (const [name, value] of Object.entries(req.headers))
        if (value !== undefined && !skip.has(name)) headers.set(name, Array.isArray(value) ? value.join(', ') : value);
      // The API limits orders and logins per shopper address, so pass on who is really calling.
      headers.set('x-forwarded-for', forwardedFor(req.headers, req.socket.remoteAddress, process.env['RENDER'] === 'true'));

      const hasBody = req.method !== 'GET' && req.method !== 'HEAD';
      const upstream = await fetch(new URL(req.originalUrl, apiUrl), {
        method: req.method,
        headers,
        body: hasBody ? (Readable.toWeb(req) as ReadableStream) : undefined,
        duplex: 'half',
        redirect: 'manual',
      } as RequestInit);

      res.status(upstream.status);
      upstream.headers.forEach((value, name) => skip.has(name) || res.setHeader(name, value));
      if (upstream.body) Readable.fromWeb(upstream.body as never).pipe(res);
      else res.end();
    } catch (err) {
      next(err);
    }
  });
}

/**
 * Serve static files from /browser
 */
app.use(
  express.static(browserDistFolder, {
    maxAge: '1y',
    index: false,
    redirect: false,
  }),
);

/**
 * Handle all other requests by rendering the Angular application.
 */
app.use((req, res, next) => {
  angularApp
    .handle(req)
    .then((response) => (response ? writeResponseToNodeResponse(response, res) : next()))
    .catch(next);
});

/**
 * Start the server if this module is the main entry point, or it is ran via PM2.
 * The server listens on the port defined by the `PORT` environment variable, or defaults to 4000.
 */
if (isMainModule(import.meta.url) || process.env['pm_id']) {
  const port = process.env['PORT'] || 4000;
  app.listen(port, (error) => {
    if (error) {
      throw error;
    }

    console.log(`Node Express server listening on http://localhost:${port}`);
  });
}

/**
 * Request handler used by the Angular CLI (for dev-server and during build) or Firebase Cloud Functions.
 */
export const reqHandler = createNodeRequestHandler(app);
