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
      rowVersion: 'AAAAAAAAB9E=',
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
      rowVersion: 'AAAAAAAAB9E=',
    });
  });

  // The file input, as the component sees it after a pick.
  const picked = (...names: string[]) =>
    ({ files: names.map((n) => new File(['x'], n, { type: 'image/png' })), value: 'C:\\fakepath\\x' }) as unknown as HTMLInputElement;

  it('requires a photo to add a product, then sends the fields and photos in one form', async () => {
    URL.createObjectURL ??= () => 'blob:preview';
    URL.revokeObjectURL ??= () => undefined;
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('.page-header button')!.click();
    await fixture.whenStable();
    page.querySelector('aside form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    expect(page.querySelector('aside .error')?.textContent).toBe('Add at least one photo.');
    http.expectNone('/api/tenant/products');

    const component = fixture.componentInstance as unknown as { pick(i: HTMLInputElement): void; name: { set(v: string): void } };
    component.pick(picked('front.png', 'back.png'));
    component.name.set('Linen trousers');
    await fixture.whenStable();
    expect(page.querySelectorAll('.gallery li').length).toBe(2);
    expect(page.querySelector('.gallery li.is-main')?.textContent).toContain('Main');

    page.querySelector('aside form')!.dispatchEvent(new Event('submit'));
    const req = http.expectOne((r) => r.method === 'POST' && r.url === '/api/tenant/products');
    const form = req.request.body as FormData;
    expect(form.get('name')).toBe('Linen trousers');
    expect(form.get('stockQuantity')).toBe('0');
    expect((form.getAll('images') as File[]).map((f) => f.name)).toEqual(['front.png', 'back.png']);
  });

  it('changes photos without touching the form, and keeps the last photo', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('button[aria-label="Edit Linen shirt"]')!.click();
    const photos = [
      { id: 'a', fileName: 'a.png', isPrimary: true, sortOrder: 0 },
      { id: 'b', fileName: 'b.png', isPrimary: false, sortOrder: 1 },
    ];
    http.expectOne('/api/tenant/products/1').flush({
      ...shirt, images: photos, description: null, lastChangedAt: '2026-12-14T10:00:00Z', lastChangedBy: null, rowVersion: 'AAAAAAAAB9E=',
    });
    await fixture.whenStable();
    const stock = page.querySelector<HTMLInputElement>('input[name=stock]')!;
    stock.value = '61';
    stock.dispatchEvent(new Event('input'));

    page.querySelector<HTMLButtonElement>('button[aria-label="Make photo 2 the main one"]')!.click();
    http.expectOne((r) => r.method === 'PUT' && r.url === '/api/tenant/products/1/images/b/primary')
      .flush([{ ...photos[0], isPrimary: false }, { ...photos[1], isPrimary: true }]);
    http.expectOne('/api/tenant/products').flush([shirt, scarf]);
    await fixture.whenStable();
    expect(page.querySelector('.gallery li.is-main img')?.getAttribute('src')).toBe('/media/products/b.png');
    expect(page.querySelector<HTMLInputElement>('input[name=stock]')!.value).toBe('61');   // what was typed stays

    vi.spyOn(window, 'confirm').mockReturnValue(true);
    page.querySelector<HTMLButtonElement>('button[aria-label="Delete photo 1"]')!.click();
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/tenant/products/1/images/a').flush([{ ...photos[1], isPrimary: true }]);
    http.expectOne('/api/tenant/products').flush([shirt, scarf]);
    await fixture.whenStable();
    expect(page.querySelector<HTMLButtonElement>('button[aria-label="Delete photo 1"]')!.disabled).toBe(true);

    page.querySelector('aside form')!.dispatchEvent(new Event('submit'));
    const save = http.expectOne((r) => r.method === 'PUT' && r.url === '/api/tenant/products/1');
    expect(save.request.body).toMatchObject({ stockQuantity: 61, rowVersion: 'AAAAAAAAB9E=' });
  });
});
