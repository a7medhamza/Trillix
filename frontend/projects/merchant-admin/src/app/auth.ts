import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';

const TOKEN_KEY = 'trillix.accessToken';
/** The SuperAdmin's platform token, put aside while he works inside a tenant. */
const PLATFORM_TOKEN_KEY = 'trillix.platformToken';
const ROLE_CLAIM = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';
const NAME_CLAIM = 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name';

export interface Claims {
  role?: string;
  name?: string;
  exp?: number;
  /** Set when the token works inside a tenant. */
  tenantSlug?: string;
}

/** Holds the access token (sessionStorage, same as the legacy admin UI) and reads its claims. */
@Injectable({ providedIn: 'root' })
export class AuthService {
  get token(): string | null {
    return sessionStorage.getItem(TOKEN_KEY);
  }

  /** Reads the claims from the JWT payload. The server still checks the signature on every call. */
  claims(token = this.token): Claims {
    if (!token) return {};
    try {
      const payload = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
      const json = JSON.parse(atob(payload));
      return { role: json[ROLE_CLAIM] ?? json.role, name: json[NAME_CLAIM], exp: json.exp, tenantSlug: json.tenant_slug };
    } catch {
      return {};
    }
  }

  private valid(c: Claims): boolean {
    return !!c.exp && c.exp * 1000 > Date.now();
  }

  /** Signed in to the platform console (a SuperAdmin token not inside a tenant). */
  isSuperAdmin(): boolean {
    const c = this.claims();
    return this.valid(c) && c.role === 'SuperAdmin' && !c.tenantSlug;
  }

  /** Signed in to this tenant's administration. */
  isInTenant(slug: string): boolean {
    const c = this.claims();
    return this.valid(c) && c.tenantSlug === slug;
  }

  /** A SuperAdmin working inside a tenant who can go back to the platform console. */
  isImpersonating(): boolean {
    return !!sessionStorage.getItem(PLATFORM_TOKEN_KEY) && !!this.claims().tenantSlug;
  }

  save(token: string): void {
    sessionStorage.setItem(TOKEN_KEY, token);
  }

  /** Switches to a tenant token, keeping the platform token to come back to. */
  enterTenant(tenantToken: string): void {
    if (this.token) sessionStorage.setItem(PLATFORM_TOKEN_KEY, this.token);
    this.save(tenantToken);
  }

  /** Back to the platform console; false when there is no platform token to return to. */
  leaveTenant(): boolean {
    const platform = sessionStorage.getItem(PLATFORM_TOKEN_KEY);
    sessionStorage.removeItem(PLATFORM_TOKEN_KEY);
    if (!platform) return false;
    this.save(platform);
    return true;
  }

  logout(): void {
    sessionStorage.removeItem(TOKEN_KEY);
    sessionStorage.removeItem(PLATFORM_TOKEN_KEY);
  }
}

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const token = auth.token;
  const request = token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

  return next(request).pipe(
    catchError((err: HttpErrorResponse) => {
      // shortcut: no refresh-token flow yet, an expired token (15 min) sends the user back to login.
      if (err.status === 401 && token) {
        const slug = auth.claims(token).tenantSlug;
        auth.logout();
        router.navigate(slug ? ['/', slug, 'login'] : ['/login']);
      }
      return throwError(() => err);
    }),
  );
};

export const superAdminGuard: CanActivateFn = () =>
  inject(AuthService).isSuperAdmin() || inject(Router).createUrlTree(['/login']);

export const tenantGuard: CanActivateFn = (route) => {
  const slug = route.paramMap.get('slug')!;
  return inject(AuthService).isInTenant(slug) || inject(Router).createUrlTree(['/', slug, 'login']);
};

/** Backend errors arrive as ProblemDetails: show the detail, else the validation messages. */
export function errorMessage(err: unknown): string {
  const e = err as HttpErrorResponse;
  if (e?.status === 403) return "You don't have permission to do this.";
  const problem = e?.error as { detail?: string; errors?: Record<string, string[]> } | null;
  if (problem?.detail) return problem.detail;
  if (problem?.errors) return Object.values(problem.errors).flat().join(' ');
  if (e?.status === 0) return 'Cannot reach the server. Is the API running?';
  return `Request failed (${e?.status ?? 'unknown'}).`;
}
