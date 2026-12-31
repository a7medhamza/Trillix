import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { PLATFORM_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding, withRouterConfig } from '@angular/router';
import { App } from './app';
import { routes } from './app.routes';
import { Basket } from './basket';

const atlas = { id: 'p1', slug: 'atlas', name: 'Atlas', price: 42.5, stockQuantity: 2, image: null };

describe('Storefront routes', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    localStorage.clear();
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
  });

  async function open(url: string, answers: Record<string, unknown> = {}) {
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl(url);
    // Answer the API calls as the pages make them (a null answer is a 404); whenStable waits for open calls.
    for (let round = 0; round < 5; round++) {
      fixture.detectChanges();
      await new Promise((r) => setTimeout(r));
      for (const req of http.match(() => true)) {
        const body = answers[req.request.url];
        if (body === null) req.flush("", { status: 404, statusText: "Not Found" });
        else req.flush(body ?? null);
      }
    }
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the store from the API with its products and basket count', async () => {
    localStorage.setItem('trillix.basket.old-books', JSON.stringify([{ productId: 'p1', productSlug: 'atlas', name: 'Atlas', price: 42.5, image: null, quantity: 2, maxQuantity: 2 }]));
    const page = await open('/old-books', {
      '/api/stores/old-books': { name: 'Old Books', slug: 'old-books' },
      '/api/stores/old-books/products': { items: [atlas, { ...atlas, id: 'p2', slug: 'map', name: 'Map', stockQuantity: 0 }], total: 2, page: 1, pageSize: 24 },
    });
    expect(page.querySelector('.store-name')?.textContent).toContain('Old Books');
    expect(page.querySelector('.basket-link')?.getAttribute('href')).toBe('/old-books/basket');
    expect(page.querySelector('.basket-link .count')?.textContent).toBe('2');
    const cards = page.querySelectorAll('.grid .card');
    expect([...cards].map((c) => c.querySelector('.name')?.textContent)).toEqual(['Atlas', 'Map']);
    expect(cards[0].querySelector('a')?.getAttribute('href')).toBe('/old-books/p/atlas');
    expect(cards[1].textContent).toContain('Out of stock');
  });

  it("shows the store's logo as badge and favicon, or the initial without one", async () => {
    const icon = document.head.appendChild(Object.assign(document.createElement('link'), { rel: 'icon', type: 'image/x-icon' }));
    icon.setAttribute('href', 'favicon.ico');
    const products = { items: [], total: 0, page: 1, pageSize: 24 };
    try {
      const withLogo = await open('/lamps', { '/api/stores/lamps': { name: 'Lamps', slug: 'lamps', logo: 'l.png' }, '/api/stores/lamps/products': products });
      expect(withLogo.querySelector('img.store-logo')?.getAttribute('src')).toBe('/media/products/l.png');
      expect(icon.getAttribute('href')).toBe('/media/products/l.png');
      expect(icon.hasAttribute('type')).toBe(false);

      const without = await open('/books', { '/api/stores/books': { name: 'Books', slug: 'books', logo: null }, '/api/stores/books/products': products });
      expect(without.querySelector('.store-logo')?.textContent).toBe('B');
      expect(icon.getAttribute('href')).toBe('favicon.ico');
    } finally {
      icon.remove();
    }
  });

  it('adds a product to the basket from its page, up to the stock', async () => {
    const page = await open('/shop/p/atlas', {
      '/api/stores/shop': { name: 'Shop', slug: 'shop' },
      '/api/stores/shop/products/atlas': { ...atlas, description: 'Maps', images: [] },
    });
    expect(page.querySelector('h1')?.textContent).toBe('Atlas');
    const add = page.querySelector<HTMLButtonElement>('.buy button')!;
    add.click();
    add.click();
    add.click(); // only 2 in stock
    expect(TestBed.inject(Basket).count()).toBe(2);
    expect(JSON.parse(localStorage.getItem('trillix.basket.shop')!)[0].quantity).toBe(2);
  });

  it('shows the basket and checkout summary', async () => {
    localStorage.setItem('trillix.basket.shop', JSON.stringify([{ productId: 'p1', productSlug: 'atlas', name: 'Atlas', price: 42.5, image: null, quantity: 2, maxQuantity: 2 }]));
    const basket = await open('/shop/basket', {
      '/api/stores/shop': { name: 'Shop', slug: 'shop' },
      '/api/stores/shop/products/atlas': { ...atlas, description: null, images: [] },
    });
    expect(basket.querySelector('h1')?.textContent).toBe('Your basket');
    expect(basket.querySelector('.line .line-total')?.textContent).toBe('85.00');
    expect(basket.querySelector('.summary .total dd')?.textContent).toBe('85.00');
    expect(basket.querySelector('.summary a.button')?.getAttribute('href')).toBe('/shop/checkout');
    const checkout = await open('/shop/checkout', {
      '/api/stores/shop': { name: 'Shop', slug: 'shop' },
      '/api/stores/shop/products/atlas': { ...atlas, description: null, images: [] },
    });
    expect(checkout.querySelectorAll('form input, form textarea').length).toBe(5);
    expect(checkout.querySelector('.summary')?.textContent).toContain('2 × Atlas');
  });

  it('answers unknown stores, products and addresses with a not-found page', async () => {
    expect((await open('/nope', { '/api/stores/nope': null, '/api/stores/nope/products': null })).querySelector('h1')?.textContent).toContain("doesn't exist");
    const product = await open('/shop/p/gone', { '/api/stores/shop': { name: 'Shop', slug: 'shop' }, '/api/stores/shop/products/gone': null });
    expect(product.querySelector('h1')?.textContent).toBe('Product not found');
    expect((await open('/')).querySelector('h1')?.textContent).toContain("doesn't exist");
    expect((await open('/shop/nope/really')).querySelector('h1')?.textContent).toContain("doesn't exist");
  });
});
