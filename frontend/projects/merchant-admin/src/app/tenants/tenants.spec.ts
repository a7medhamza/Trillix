import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from '../auth';
import { Tenants } from './tenants';

describe('Tenants', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [Tenants],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
  });

  it('loads the tenants and lists them', async () => {
    const fixture = TestBed.createComponent(Tenants);
    fixture.detectChanges();

    TestBed.inject(HttpTestingController).expectOne('/api/platform/tenants').flush([
      { id: '1', name: 'Shop', slug: 'shop', isActive: true, createdAt: '2026-12-13T10:00:00Z', updatedAt: null },
    ]);
    await fixture.whenStable();

    const rows = (fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr');
    expect(rows.length).toBe(1);
    expect(rows[0].textContent).toContain('Shop');
    expect(rows[0].textContent).toContain('Active');
  });

  it('uploads and removes the logo of the tenant being edited', async () => {
    const shop = { id: '1', name: 'Shop', slug: 'shop', isActive: true, createdAt: '2026-12-13T10:00:00Z', updatedAt: null };
    const fixture = TestBed.createComponent(Tenants);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/platform/tenants').flush([{ ...shop, logo: null }]);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    page.querySelector<HTMLButtonElement>('button[aria-label="Edit Shop"]')!.click();
    await fixture.whenStable();

    const input = page.querySelector<HTMLInputElement>('.logo-field input[type=file]')!;
    const file = new File(['x'], 'logo.png', { type: 'image/png' });
    Object.defineProperty(input, 'files', { value: [file] });
    input.dispatchEvent(new Event('change'));
    const put = http.expectOne('/api/platform/tenants/1/logo');
    expect(put.request.method).toBe('PUT');
    expect((put.request.body as FormData).get('image')).toBe(file);
    put.flush(null);
    http.expectOne('/api/platform/tenants').flush([{ ...shop, logo: 'l.png' }]);
    await fixture.whenStable();
    expect(page.querySelector('.logo-field img')?.getAttribute('src')).toBe('/media/products/l.png');

    page.querySelector<HTMLButtonElement>('.logo-field button')!.click();
    const del = http.expectOne('/api/platform/tenants/1/logo');
    expect(del.request.method).toBe('DELETE');
    del.flush(null);
    http.expectOne('/api/platform/tenants').flush([{ ...shop, logo: null }]);
    await fixture.whenStable();
    expect(page.querySelector('.logo-field img')).toBeNull();
  });

  it('enters a tenant: keeps the platform token and opens /{slug}', async () => {
    const auth = TestBed.inject(AuthService);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    auth.save('platform-token');
    const fixture = TestBed.createComponent(Tenants);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/platform/tenants').flush([
      { id: '1', name: 'Shop', slug: 'shop', isActive: true, createdAt: '2026-12-13T10:00:00Z', updatedAt: null },
    ]);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button[aria-label="Enter Shop"]')!.click();
    const req = http.expectOne('/api/platform/tenants/1/enter');
    expect(req.request.method).toBe('POST');
    req.flush({ accessToken: 'tenant-token' });

    expect(auth.token).toBe('tenant-token');
    expect(navigate).toHaveBeenCalledWith(['/', 'shop']);
    expect(auth.leaveTenant()).toBe(true);
    expect(auth.token).toBe('platform-token');
    sessionStorage.clear();
  });
});
