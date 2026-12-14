import { HttpErrorResponse } from '@angular/common/http';
import { AuthService, errorMessage } from './auth';

// Unsigned test tokens: only the payload matters to AuthService.claims().
function token(payload: object): string {
  return `x.${btoa(JSON.stringify(payload))}.x`;
}
const ROLE = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';
const inOneHour = Math.floor(Date.now() / 1000) + 3600;

describe('AuthService', () => {
  const auth = new AuthService();
  afterEach(() => sessionStorage.clear());

  it('accepts an unexpired SuperAdmin token', () => {
    auth.save(token({ [ROLE]: 'SuperAdmin', exp: inOneHour }));
    expect(auth.isSuperAdmin()).toBe(true);
  });

  it('rejects other roles, expired tokens and garbage', () => {
    auth.save(token({ [ROLE]: 'Admin', exp: inOneHour }));
    expect(auth.isSuperAdmin()).toBe(false);
    auth.save(token({ [ROLE]: 'SuperAdmin', exp: 1 }));
    expect(auth.isSuperAdmin()).toBe(false);
    auth.save('not-a-jwt');
    expect(auth.isSuperAdmin()).toBe(false);
  });
});

describe('AuthService tenants', () => {
  const auth = new AuthService();
  afterEach(() => sessionStorage.clear());
  const platform = token({ [ROLE]: 'SuperAdmin', exp: inOneHour });
  const inShop = token({ [ROLE]: 'SuperAdmin', exp: inOneHour, tenant_slug: 'shop' });

  it('scopes a tenant token to its own tenant, not the platform', () => {
    auth.save(token({ [ROLE]: 'Admin', exp: inOneHour, tenant_slug: 'shop' }));
    expect(auth.isInTenant('shop')).toBe(true);
    expect(auth.isInTenant('other')).toBe(false);
    expect(auth.isSuperAdmin()).toBe(false);
    expect(auth.isImpersonating()).toBe(false);
  });

  it('enters a tenant and goes back to the platform token', () => {
    auth.save(platform);
    auth.enterTenant(inShop);
    expect(auth.isImpersonating()).toBe(true);
    expect(auth.isInTenant('shop')).toBe(true);
    expect(auth.isSuperAdmin()).toBe(false);

    expect(auth.leaveTenant()).toBe(true);
    expect(auth.token).toBe(platform);
    expect(auth.isSuperAdmin()).toBe(true);
    expect(auth.isImpersonating()).toBe(false);
  });

  it('has no platform to go back to after signing in on the tenant page', () => {
    auth.save(inShop);
    expect(auth.isImpersonating()).toBe(false);
    expect(auth.leaveTenant()).toBe(false);
  });
});

describe('errorMessage', () => {
  const error = (status: number, body: unknown) => new HttpErrorResponse({ status, error: body });

  it('reads the ProblemDetails the API returns', () => {
    expect(errorMessage(error(409, { title: 'Conflict', detail: 'Slug already exists.' }))).toBe('Slug already exists.');
    expect(errorMessage(error(400, { errors: { Name: ['Too long.'], Slug: ['Required.'] } }))).toBe('Too long. Required.');
  });

  it('explains 403, an unreachable server and unknown errors', () => {
    expect(errorMessage(error(403, { title: 'Forbidden' }))).toBe("You don't have permission to do this.");
    expect(errorMessage(error(0, null))).toBe('Cannot reach the server. Is the API running?');
    expect(errorMessage(error(500, { title: 'Server error' }))).toBe('Request failed (500).');
  });
});
