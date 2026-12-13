import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';

const TOKEN_KEY = 'trillix.accessToken';
const ROLE_CLAIM = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';

/** Holds the access token (sessionStorage, same as the legacy admin UI) and reads its claims. */
@Injectable({ providedIn: 'root' })
export class AuthService {
  get token(): string | null {
    return sessionStorage.getItem(TOKEN_KEY);
  }

  /** Reads the role and expiry from the JWT payload. The server still checks the signature on every call. */
  claims(token = this.token): { role?: string; exp?: number } {
    if (!token) return {};
    try {
      const payload = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
      const json = JSON.parse(atob(payload));
      return { role: json[ROLE_CLAIM] ?? json.role, exp: json.exp };
    } catch {
      return {};
    }
  }

  isSuperAdmin(): boolean {
    const { role, exp } = this.claims();
    return role === 'SuperAdmin' && !!exp && exp * 1000 > Date.now();
  }

  save(token: string): void {
    sessionStorage.setItem(TOKEN_KEY, token);
  }

  logout(): void {
    sessionStorage.removeItem(TOKEN_KEY);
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
        auth.logout();
        router.navigate(['/login']);
      }
      return throwError(() => err);
    }),
  );
};

export const superAdminGuard: CanActivateFn = () =>
  inject(AuthService).isSuperAdmin() || inject(Router).createUrlTree(['/login']);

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
