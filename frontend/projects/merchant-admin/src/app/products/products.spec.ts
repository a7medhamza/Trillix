import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Products } from './products';

const shirt = { id: '1', name: 'Linen shirt', sku: 'LS-014', price: 45, stockQuantity: 62, isActive: true, images: [] };
const scarf = { id: '2', name: 'Wool scarf', sku: 'WS-002', price: 29.5, stockQuantity: 0, isActive: false, images: [] };

describe('Products', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [Products], providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  async function render() {
    const fixture = TestBed.createComponent(Products);
    fixture.detectChanges();
    http.expectOne('/api/tenant/products').flush([shirt, scarf]);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  it('lists products with price, stock and status, and counts them per tab', async () => {
    const { page } = await render();
    const rows = page.querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('45.00');
    expect(rows[1].textContent).toContain('Out of stock');
    expect(rows[1].textContent).toContain('Inactive');
    const tabs = [...page.querySelectorAll('.tabs button')].map((b) => b.textContent!.trim());
    expect(tabs).toEqual(['All 2', 'Active 1', 'Inactive 1', 'Out of stock 1']);
  });

  it('filters by tab and by SKU search', async () => {
    const { fixture, page } = await render();
    (page.querySelectorAll('.tabs button')[3] as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(page.querySelectorAll('tbody tr').length).toBe(1);
    expect(page.querySelector('tbody tr')!.textContent).toContain('Wool scarf');

    (page.querySelectorAll('.tabs button')[0] as HTMLButtonElement).click();
    const input = page.querySelector<HTMLInputElement>('input[type=search]')!;
    input.value = 'ls-0';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(page.querySelectorAll('tbody tr').length).toBe(1);
    expect(page.querySelector('tbody tr')!.textContent).toContain('Linen shirt');
  });

  it('loads the full product into the drawer and saves every field with one PUT', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('button[aria-label="Edit Linen shirt"]')!.click();
    http.expectOne('/api/tenant/products/1').flush({
      ...shirt,
      description: 'Light summer shirt',
      lastChangedAt: '2026-12-14T10:00:00Z',
      lastChangedBy: 'Karim Haddad',
    });
    await fixture.whenStable();
    expect(page.querySelector('aside h2')?.textContent).toContain('Edit · Linen shirt');
    expect(page.querySelector('aside')?.textContent).toContain('Last changed by Karim Haddad');

    page.querySelector('aside form')!.dispatchEvent(new Event('submit'));
    const req = http.expectOne('/api/tenant/products/1');
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({
      name: 'Linen shirt',
      sku: 'LS-014',
      price: 45,
      stockQuantity: 62,
      description: 'Light summer shirt',
      isActive: true,
    });
  });
});
