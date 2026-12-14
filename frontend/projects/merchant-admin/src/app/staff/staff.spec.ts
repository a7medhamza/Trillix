import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Staff } from './staff';

describe('Staff', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [Staff],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  async function render() {
    const fixture = TestBed.createComponent(Staff);
    fixture.detectChanges();
    http.expectOne('/api/tenant/staff').flush([
      { id: '7', fullName: 'Shop Owner', email: 'owner@shop.test', role: 'Admin', isActive: true, createdAt: '2026-12-14T10:00:00Z' },
      { id: '8', fullName: 'Clerk', email: 'clerk@shop.test', role: 'Admin', isActive: false, createdAt: '2026-12-14T10:00:00Z' },
    ]);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  it("lists the tenant's staff with initials and status", async () => {
    const { page } = await render();
    const rows = page.querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    expect(rows[0].querySelector('.avatar')?.textContent).toBe('SO');
    expect(rows[0].textContent).toContain('owner@shop.test');
    expect(rows[1].textContent).toContain('Deactivated');
    expect(page.querySelector('h1')?.textContent).toContain('2 people');
  });

  it('filters by search text and status', async () => {
    const { fixture, page } = await render();
    const input = page.querySelector<HTMLInputElement>('input[type=search]')!;
    input.value = 'clerk';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(page.querySelectorAll('tbody tr').length).toBe(1);

    input.value = '';
    input.dispatchEvent(new Event('input'));
    const status = page.querySelector<HTMLSelectElement>('select')!;
    status.value = 'active';
    status.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    const rows = page.querySelectorAll('tbody tr');
    expect(rows.length).toBe(1);
    expect(rows[0].textContent).toContain('Shop Owner');
  });

  it('edits in the drawer with an empty password, so the server keeps the current one', async () => {
    const { fixture, page } = await render();
    expect(page.querySelector('aside.drawer')).toBeNull();
    page.querySelector<HTMLButtonElement>('button[aria-label="Edit Shop Owner"]')!.click();
    await fixture.whenStable();
    expect(page.querySelector('aside.drawer h2')?.textContent).toContain('Edit · Shop Owner');
    expect(page.querySelector<HTMLInputElement>('input[name=password]')!.placeholder).toBe('Leave empty to keep');

    page.querySelector('aside form')!.dispatchEvent(new Event('submit'));
    const req = http.expectOne('/api/tenant/staff/7');
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ fullName: 'Shop Owner', email: 'owner@shop.test', password: '', isActive: true });
  });
});
