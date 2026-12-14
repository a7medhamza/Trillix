import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { Staff } from './staff';

describe('Staff', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [Staff],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'shop' }) } } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  async function render() {
    const fixture = TestBed.createComponent(Staff);
    fixture.detectChanges();
    http.expectOne('/api/tenant/staff').flush([
      { id: '7', fullName: 'Owner', email: 'owner@shop.test', role: 'Admin', isActive: true, createdAt: '2026-12-14T10:00:00Z' },
    ]);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  it("lists the tenant's staff", async () => {
    const { page } = await render();
    const rows = page.querySelectorAll('tbody tr');
    expect(rows.length).toBe(1);
    expect(rows[0].textContent).toContain('owner@shop.test');
    expect(rows[0].textContent).toContain('Active');
  });

  it('edits a member with an empty password, so the server keeps the current one', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('button[aria-label="Edit Owner"]')!.click();
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('input[name=password]')!.placeholder).toBe('Leave empty to keep');

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    const req = http.expectOne('/api/tenant/staff/7');
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ fullName: 'Owner', email: 'owner@shop.test', password: '', isActive: true });
  });
});
