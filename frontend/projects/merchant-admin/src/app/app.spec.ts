import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { AuthService } from './auth';

// Unsigned test tokens: only the payload matters to AuthService.claims().
function token(payload: object): string {
  return `x.${btoa(JSON.stringify(payload))}.x`;
}
const ROLE = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';
const inOneHour = Math.floor(Date.now() / 1000) + 3600;

describe('App', () => {
  it('should create the app', async () => {
    await TestBed.configureTestingModule({ imports: [App] }).compileComponents();
    expect(TestBed.createComponent(App).componentInstance).toBeTruthy();
  });
});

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
