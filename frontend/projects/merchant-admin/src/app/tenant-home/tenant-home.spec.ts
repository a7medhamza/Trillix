import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { AuthService } from '../auth';
import { TenantHome } from './tenant-home';

const token = (payload: object) => `x.${btoa(JSON.stringify(payload))}.x`;
const NAME = 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name';

describe('TenantHome', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [TenantHome],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'shop' }) } } },
      ],
    });
  });
  afterEach(() => sessionStorage.clear());

  async function render() {
    const fixture = TestBed.createComponent(TenantHome);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController)
      .expectOne('/api/tenant')
      .flush({ id: '1', name: 'Shop Ltd', slug: 'shop', isActive: true });
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the impersonation banner to a SuperAdmin who entered from the platform', async () => {
    const auth = TestBed.inject(AuthService);
    auth.save('platform-token');
    auth.enterTenant(token({ [NAME]: 'Root', tenant_slug: 'shop' }));

    const page = await render();
    expect(page.querySelector('h1')?.textContent).toContain('Shop Ltd');
    expect(page.querySelector('.impersonation')?.textContent).toContain('Root');
  });

  it("has no banner for the tenant's own staff", async () => {
    TestBed.inject(AuthService).save(token({ [NAME]: 'Owner', tenant_slug: 'shop' }));
    const page = await render();
    expect(page.querySelector('.impersonation')).toBeNull();
    expect(page.textContent).toContain('Owner');
  });
});
