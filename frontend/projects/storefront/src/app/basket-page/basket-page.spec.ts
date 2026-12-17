import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { PLATFORM_ID } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding, withRouterConfig } from '@angular/router';
import { App } from '../app';
import { routes } from '../app.routes';

const line = (slug: string, quantity: number) => ({
  productId: slug, productSlug: slug, name: slug, price: 5, image: null, quantity, maxQuantity: 9,
});
// What the store has now, by product: 'ok' has enough, 'low' 2, 'empty' none, 'gone' isn't sold, 'down' can't be asked.
const stock: Record<string, number | null> = { ok: 9, low: 2, empty: 0 };

describe('Basket page stock flags', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<App>;
  let page: HTMLElement;

  async function settle() {
    for (let round = 0; round < 4; round++) {
      fixture.detectChanges();
      await new Promise((r) => setTimeout(r));
      for (const req of http.match(() => true)) {
        const slug = req.request.url.split('/').pop()!;
        if (req.request.url === '/api/stores/shop') req.flush({ name: 'Shop', slug: 'shop' });
        else if (slug === 'down') req.flush('', { status: 503, statusText: 'Unavailable' });
        else if (slug in stock) req.flush({ id: slug, slug, name: slug, description: null, price: 5, stockQuantity: stock[slug], images: [] });
        else req.flush('', { status: 404, statusText: 'Not Found' });
      }
    }
    fixture.detectChanges();
  }

  const flags = () =>
    [...page.querySelectorAll('.line.flagged')].map((li) => `${li.querySelector('.what a')?.textContent}: ${li.querySelector('.flag')?.textContent}`);

  beforeEach(async () => {
    localStorage.clear();
    localStorage.setItem('trillix.basket.shop', JSON.stringify([line('ok', 3), line('low', 5), line('empty', 1), line('gone', 1), line('down', 4)]));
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
    await TestBed.inject(Router).navigateByUrl('/shop/basket');
    await settle();
  });

  it('flags only the lines the store can’t sell in that quantity, and blocks checkout', () => {
    expect(flags()).toEqual([
      'low: Only 2 left: lower the quantity to order.',
      'empty: Out of stock: remove it to order.',
      'gone: No longer available: remove it to order.',
    ]);
    expect(page.querySelector('.flag-banner')?.textContent).toContain('3 products don’t have enough stock');
    expect(page.querySelector('.summary a.button')?.classList).toContain('disabled');
    expect(page.querySelector('.summary a.button')?.getAttribute('href')).toBeNull();
  });

  it('leaves the basket as it is: the shopper decides what to change', () => {
    expect(JSON.parse(localStorage.getItem('trillix.basket.shop')!).map((l: { quantity: number }) => l.quantity)).toEqual([3, 5, 1, 1, 4]);
  });

  it('clears each flag as the shopper fixes the line, then allows checkout', () => {
    const qty = page.querySelectorAll<HTMLInputElement>('.line.flagged input')[0];
    qty.value = '2';
    qty.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(flags().length).toBe(2);
    expect(page.querySelector('.flag-banner')?.textContent).toContain('2 products');

    for (const remove of page.querySelectorAll<HTMLButtonElement>('.line.flagged button.link')) remove.click();
    fixture.detectChanges();
    expect(flags()).toEqual([]);
    expect(page.querySelector('.flag-banner')).toBeNull();
    expect(page.querySelector('.summary a.button')?.getAttribute('href')).toBe('/shop/checkout');
  });
});
