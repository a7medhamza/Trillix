import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { PLATFORM_ID } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding, withRouterConfig } from '@angular/router';
import { App } from '../app';
import { routes } from '../app.routes';

const atlas = { id: 'p1', slug: 'atlas', name: 'Atlas', description: null, price: 10, stockQuantity: 9, images: [] };

describe('Checkout', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<App>;
  let page: HTMLElement;

  // Lets the page make its calls, answers the GETs, and renders.
  async function settle(product: object | null = atlas) {
    for (let round = 0; round < 4; round++) {
      fixture.detectChanges();
      await new Promise((r) => setTimeout(r));
      for (const req of http.match((r) => r.method === 'GET')) {
        if (req.request.url === '/api/stores/shop') req.flush({ name: 'Shop', slug: 'shop' });
        else if (product) req.flush(product);
        else req.flush('', { status: 404, statusText: 'Not Found' });
      }
    }
    fixture.detectChanges();
  }

  function fill(values: Record<string, string>) {
    for (const [name, value] of Object.entries(values)) page.querySelector<HTMLInputElement>(`[name=${name}]`)!.value = value;
  }

  async function submit() {
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    return http.expectOne((r) => r.method === 'POST' && r.url === '/api/stores/shop/orders');
  }

  beforeEach(async () => {
    localStorage.clear();
    localStorage.setItem('trillix.basket.shop', JSON.stringify([
      { productId: 'p1', productSlug: 'atlas', name: 'Atlas', price: 10, image: null, quantity: 3, maxQuantity: 9 },
    ]));
    TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter(routes, withComponentInputBinding(), withRouterConfig({ paramsInheritanceStrategy: 'always' })),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: PLATFORM_ID, useValue: 'browser' },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(App);
    page = fixture.nativeElement;
    await TestBed.inject(Router).navigateByUrl('/shop/checkout');
  });

  it("re-checks the basket against the store's prices and stock when it opens", async () => {
    await settle({ ...atlas, price: 12, stockQuantity: 2 });
    expect(page.querySelector('.notes')?.textContent).toContain('Only 2 of “Atlas” left');
    expect(page.querySelector('.notes')?.textContent).toContain('changed from 10.00 to 12.00');
    expect(page.querySelector('.summary .total dd')?.textContent).toBe('24.00');
  });

  it('places the order with the prices the shopper saw, then empties the basket', async () => {
    await settle();
    fill({ customerName: 'Dana', customerEmail: 'dana@example.test', shippingAddress: '12 Main St' });
    const req = await submit();
    expect(req.request.body).toEqual({
      customerName: 'Dana', customerEmail: 'dana@example.test', customerPhone: '', shippingAddress: '12 Main St', note: '',
      lines: [{ productId: 'p1', quantity: 3, unitPrice: 10 }],
    });
    req.flush({ number: 7, total: 30, trackingToken: 'TOKEN', emailSent: true }, { status: 201, statusText: 'Created' });
    await settle();
    expect(page.querySelector('.placed')?.textContent).toContain('#7');
    expect(page.querySelector('.placed')?.textContent).toContain('30.00');
    expect(page.querySelector('.placed')?.textContent).toContain('We sent a confirmation to your email.');
    expect(page.querySelector('.placed a.button')?.getAttribute('href')).toBe('/shop/orders/TOKEN');
    expect(JSON.parse(localStorage.getItem('trillix.basket.shop')!)).toEqual([]);
  });

  it('warns when the confirmation email failed, and still gives the link', async () => {
    await settle();
    fill({ customerName: 'Dana', customerEmail: 'dana@example.test', shippingAddress: '12 Main St' });
    (await submit()).flush({ number: 7, total: 30, trackingToken: 'TOKEN', emailSent: false }, { status: 201, statusText: 'Created' });
    await settle();
    expect(page.querySelector('.placed')?.textContent).toContain("We couldn't email your confirmation. Keep this link to follow your order.");
    expect(page.querySelector('.placed a.button')?.getAttribute('href')).toBe('/shop/orders/TOKEN');
  });

  it("shows why the store refused the order and re-checks the basket", async () => {
    await settle();
    fill({ customerName: 'Dana', customerEmail: 'dana@example.test', shippingAddress: '12 Main St' });
    (await submit()).flush({ detail: '“Atlas” is out of stock.' }, { status: 409, statusText: 'Conflict' });
    await settle({ ...atlas, stockQuantity: 0 });
    expect(page.querySelector('.error')?.textContent).toContain('“Atlas” is out of stock.');
    expect(page.querySelector('.notes')?.textContent).toContain('out of stock and was removed');
    expect(page.querySelector<HTMLButtonElement>('button[type=submit]')!.disabled).toBe(true);
    expect(localStorage.getItem('trillix.basket.shop')).toBe('[]');
  });
});
