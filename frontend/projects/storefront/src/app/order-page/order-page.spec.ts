import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding, withRouterConfig } from '@angular/router';
import { App } from '../app';
import { routes } from '../app.routes';

const url = '/api/stores/shop/orders/TOKEN';
const order = {
  number: 7, status: 'Confirmed', canCancel: true, total: 30, createdAt: '2026-12-30T10:00:00Z',
  lines: [{ productName: 'Atlas', unitPrice: 10, quantity: 3, lineTotal: 30 }],
};

describe('Order page', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<App>;
  let page: HTMLElement;

  // Lets the page make its calls, answers the GETs, and renders.
  async function settle(answer: object | null) {
    for (let round = 0; round < 4; round++) {
      fixture.detectChanges();
      await new Promise((r) => setTimeout(r));
      for (const req of http.match((r) => r.method === 'GET')) {
        if (req.request.url === '/api/stores/shop') req.flush({ name: 'Shop', slug: 'shop' });
        else if (answer) req.flush(answer);
        else req.flush('', { status: 404, statusText: 'Not Found' });
      }
    }
    fixture.detectChanges();
  }

  const cancelButton = () => page.querySelector<HTMLButtonElement>('button.cancel');

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter(routes, withComponentInputBinding(), withRouterConfig({ paramsInheritanceStrategy: 'always' })),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(App);
    page = fixture.nativeElement;
    await TestBed.inject(Router).navigateByUrl('/shop/orders/TOKEN');
  });

  afterEach(() => vi.restoreAllMocks());

  it('shows the order', async () => {
    await settle(order);
    expect(page.querySelector('h1')?.textContent).toContain('#7');
    expect(page.querySelector('.order-status')?.textContent).toContain('Confirmed');
    expect(page.querySelector('.summary')?.textContent).toContain('3 × Atlas');
    expect(page.querySelector('.summary .total dd')?.textContent).toBe('30.00');
  });

  it("offers no cancelling once it can't be done", async () => {
    await settle({ ...order, status: 'Shipped', canCancel: false });
    expect(cancelButton()).toBeNull();
    expect(page.textContent).toContain('contact the store');
  });

  it('confirms a new order with one click', async () => {
    await settle({ ...order, status: 'New' });
    page.querySelector<HTMLButtonElement>('button.confirm')!.click();
    const req = http.expectOne(`${url}/confirm`);
    expect(req.request.method).toBe('POST');
    req.flush(null, { status: 204, statusText: 'No Content' });
    await settle(order);
    expect(page.querySelector('.order-status')?.textContent).toContain('Confirmed');
    expect(page.querySelector('button.confirm')).toBeNull();
    expect(cancelButton()).toBeTruthy();
  });

  it('changes the address of a new order', async () => {
    await settle({ ...order, status: 'New' });
    const form = page.querySelector<HTMLFormElement>('form.address')!;
    form.querySelector('textarea')!.value = '5 Oak Ave';
    form.dispatchEvent(new Event('submit'));
    const req = http.expectOne(`${url}/address`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ shippingAddress: '5 Oak Ave' });
    req.flush(null, { status: 204, statusText: 'No Content' });
    await settle({ ...order, status: 'New' });
    expect(page.querySelector('.notice')?.textContent).toContain('Your delivery address was changed.');
    expect(page.querySelector('textarea')!.value).toBe('');
  });

  it('keeps the typed address when the change fails', async () => {
    await settle({ ...order, status: 'New' });
    const form = page.querySelector<HTMLFormElement>('form.address')!;
    form.querySelector('textarea')!.value = '5 Oak Ave';
    form.dispatchEvent(new Event('submit'));
    http.expectOne(`${url}/address`).flush('', { status: 500, statusText: 'Error' });
    await settle({ ...order, status: 'New' });
    expect(page.querySelector('.error')?.textContent).toContain("couldn't be changed");
    expect(page.querySelector('textarea')!.value).toBe('5 Oak Ave');
  });

  it('offers no address change once the order is confirmed', async () => {
    await settle(order);
    expect(page.querySelector('form.address')).toBeNull();
  });

  it('cancels only after a confirmation', async () => {
    await settle(order);
    const ask = vi.spyOn(window, 'confirm').mockReturnValue(false);
    cancelButton()!.click();
    http.expectNone(`${url}/cancel`);

    ask.mockReturnValue(true);
    cancelButton()!.click();
    const req = http.expectOne(`${url}/cancel`);
    expect(req.request.method).toBe('POST');
    req.flush(null, { status: 204, statusText: 'No Content' });
    await settle({ ...order, status: 'Cancelled', canCancel: false });
    expect(page.querySelector('.order-status')?.textContent).toContain('Cancelled');
    expect(cancelButton()).toBeNull();
  });

  it('shows why the store refused, and the order as it is now', async () => {
    await settle(order);
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    cancelButton()!.click();
    http.expectOne(`${url}/cancel`).flush({ detail: 'This order has already shipped.' }, { status: 409, statusText: 'Conflict' });
    await settle({ ...order, status: 'Shipped', canCancel: false });
    expect(page.querySelector('.error')?.textContent).toContain('This order has already shipped.');
    expect(page.querySelector('.order-status')?.textContent).toContain('Shipped');
  });

  it('says so when the link is wrong', async () => {
    await settle(null);
    expect(page.querySelector('h1')?.textContent).toContain("We can't find this order");
  });
});
