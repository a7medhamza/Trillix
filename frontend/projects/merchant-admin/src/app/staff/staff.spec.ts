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

  const lee = { id: '9', fullName: 'Lee Park', email: 'lee@shop.test', role: 'Admin', isActive: true, invited: true, createdAt: '2026-12-30T10:00:00Z' };

  async function render(...extra: object[]) {
    const fixture = TestBed.createComponent(Staff);
    fixture.detectChanges();
    http.expectOne('/api/tenant/staff').flush([
      { id: '7', fullName: 'Shop Owner', email: 'owner@shop.test', role: 'Admin', isActive: true, invited: false, createdAt: '2026-12-14T10:00:00Z' },
      { id: '8', fullName: 'Clerk', email: 'clerk@shop.test', role: 'Admin', isActive: false, invited: false, createdAt: '2026-12-14T10:00:00Z' },
      ...extra,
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

  function type(page: HTMLElement, name: string, value: string) {
    const input = page.querySelector<HTMLInputElement>(`aside input[name=${name}]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  it('adds with a name and email only, and warns when the email failed', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('.page-header button')!.click();
    await fixture.whenStable();
    expect(page.querySelector('input[name=password]')).toBeNull();

    type(page, 'fullName', 'Lee Park');
    type(page, 'email', 'lee@shop.test');
    page.querySelector('aside form')!.dispatchEvent(new Event('submit'));
    const req = http.expectOne('/api/tenant/staff');
    expect(req.request.body).toEqual({ fullName: 'Lee Park', email: 'lee@shop.test' });
    req.flush({ staff: lee, emailSent: false }, { status: 201, statusText: 'Created' });
    http.expectOne('/api/tenant/staff').flush([lee]);
    await fixture.whenStable();

    expect(page.querySelector('.notice')?.textContent).toContain('Added, but the email could not be sent. Use Resend link.');
    expect(page.querySelector('tbody .status')?.textContent).toBe('Invited');
  });

  it('resends the link, only to someone still invited', async () => {
    const { fixture, page } = await render(lee);
    page.querySelector<HTMLButtonElement>('button[aria-label="Edit Shop Owner"]')!.click();
    await fixture.whenStable();
    expect(page.querySelector('button.resend')).toBeNull();

    page.querySelector<HTMLButtonElement>('button[aria-label="Edit Lee Park"]')!.click();
    await fixture.whenStable();
    page.querySelector<HTMLButtonElement>('button.resend')!.click();
    const req = http.expectOne('/api/tenant/staff/9/invite');
    expect(req.request.method).toBe('POST');
    req.flush({ staff: lee, emailSent: true });
    await fixture.whenStable();
    expect(page.querySelector('.notice')?.textContent).toContain('A new link was sent to lee@shop.test.');
  });

  it("won't resend while the email has an unsaved correction", async () => {
    const { fixture, page } = await render(lee);
    page.querySelector<HTMLButtonElement>('button[aria-label="Edit Lee Park"]')!.click();
    await fixture.whenStable();
    type(page, 'email', 'lee.park@shop.test');
    await fixture.whenStable();
    expect(page.querySelector<HTMLButtonElement>('button.resend')!.disabled).toBe(true);
  });

  it("keeps the open form until a slow answer arrives", async () => {
    const { fixture, page } = await render(lee);
    page.querySelector<HTMLButtonElement>('button[aria-label="Edit Lee Park"]')!.click();
    await fixture.whenStable();
    page.querySelector<HTMLButtonElement>('button.resend')!.click();
    await fixture.whenStable();
    expect(page.querySelector<HTMLButtonElement>('button[aria-label="Edit Shop Owner"]')!.disabled).toBe(true);
    expect(page.querySelector<HTMLButtonElement>('.page-header button')!.disabled).toBe(true);
  });

  it('says that changing an invited email cancels the link', async () => {
    const { fixture, page } = await render(lee);
    page.querySelector<HTMLButtonElement>('button[aria-label="Edit Lee Park"]')!.click();
    await fixture.whenStable();
    type(page, 'email', 'lee.park@shop.test');
    page.querySelector('aside form')!.dispatchEvent(new Event('submit'));
    http.expectOne('/api/tenant/staff/9').flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/tenant/staff').flush([lee]);
    await fixture.whenStable();
    expect(page.querySelector('.notice')?.textContent).toContain('The old link no longer works. Use Resend link.');
  });
});
