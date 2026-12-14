import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { CurrentTenant } from '../tenant-layout/tenant-layout';
import { TenantHome } from './tenant-home';

describe('TenantHome', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [TenantHome],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), CurrentTenant],
    });
  });

  async function render(tenantActive: boolean, staff: { isActive: boolean }[]) {
    TestBed.inject(CurrentTenant).tenant.set({ id: '1', name: 'Shop Ltd', slug: 'shop', isActive: tenantActive });
    const fixture = TestBed.createComponent(TenantHome);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne('/api/tenant/staff').flush(staff);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('counts the staff and points to deactivated accounts', async () => {
    const page = await render(true, [{ isActive: true }, { isActive: true }, { isActive: false }]);
    const values = [...page.querySelectorAll('.stat .value')].map((v) => v.textContent);
    expect(values).toEqual(['3', '2', '1', 'Active']);
    expect(page.querySelector('.alert.violet')?.textContent).toContain('1deactivated staff account');
  });

  it('says when nothing needs attention, and warns about an inactive store', async () => {
    expect((await render(true, [{ isActive: true }])).textContent).toContain('Nothing needs your attention.');
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      imports: [TenantHome],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), CurrentTenant],
    });
    expect((await render(false, [])).querySelector('.alert.coral')?.textContent).toContain('inactive');
  });
});
