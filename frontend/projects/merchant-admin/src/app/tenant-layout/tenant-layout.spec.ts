import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { AuthService } from '../auth';
import { TenantLayout } from './tenant-layout';

const token = (payload: object) => `x.${btoa(JSON.stringify(payload))}.x`;
const NAME = 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name';

describe('TenantLayout', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [TenantLayout],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'shop' }) } } },
      ],
    });
  });
  afterEach(() => {
    sessionStorage.clear();
    localStorage.removeItem('trillix.sidebar');
  });

  async function render() {
    const fixture = TestBed.createComponent(TenantLayout);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController)
      .expectOne('/api/tenant')
      .flush({ id: '1', name: 'Shop Ltd', slug: 'shop', isActive: true, logo: 'l.png' });
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the tenant in the sidebar and the impersonation banner to a SuperAdmin who entered it', async () => {
    const auth = TestBed.inject(AuthService);
    auth.save('platform-token');
    auth.enterTenant(token({ [NAME]: 'Root Admin', tenant_slug: 'shop' }));

    const page = await render();
    expect(page.querySelector('.brand')?.textContent).toContain('Shop Ltd');
    expect(page.querySelector('.brand img.logo')?.getAttribute('src')).toBe('/media/products/l.png');
    expect(page.querySelector('.impersonation')?.textContent).toContain('Root Admin');
    expect(page.querySelector('.account .avatar')?.textContent).toBe('RA');
  });

  it("has no banner for the tenant's own staff", async () => {
    TestBed.inject(AuthService).save(token({ [NAME]: 'Owner', tenant_slug: 'shop' }));
    const page = await render();
    expect(page.querySelector('.impersonation')).toBeNull();
    expect(page.querySelector('.account')?.textContent).toContain('Owner');
  });

  it('collapses the sidebar to icons with the panel button, keeps titles for screen readers, and remembers it', async () => {
    TestBed.inject(AuthService).save(token({ [NAME]: 'Owner', tenant_slug: 'shop' }));
    const page = await render();
    const toggle = page.querySelector<HTMLButtonElement>('.panel-bar button')!;
    expect(toggle.getAttribute('aria-expanded')).toBe('true');

    toggle.click();
    TestBed.tick();
    expect(page.querySelector('.sidebar')?.classList).toContain('collapsed');
    expect(toggle.getAttribute('aria-label')).toBe('Expand sidebar');
    expect(page.querySelector('a[href="/shop/staff"]')?.textContent).toContain('Staff');
    expect(localStorage.getItem('trillix.sidebar')).toBe('closed');
  });
});
