import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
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
});
