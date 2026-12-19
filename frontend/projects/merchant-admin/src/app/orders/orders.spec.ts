import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Orders } from './orders';

const row = (number: number, status: string, customerName = 'Dana Smith') => ({
  id: `o${number}`, number, status, customerName, customerEmail: `${customerName.split(' ')[0].toLowerCase()}@example.test`,
  items: 2, total: 27.5, createdAt: '2026-12-17T10:00:00Z',
});
const list = [row(3, 'New', 'Sam Lee'), row(2, 'Shipped'), row(1, 'Cancelled')];
const details = (status: string, nextStatuses: string[], lastChangedBy: string | null = null) => ({
  ...row(3, status, 'Sam Lee'), nextStatuses, customerPhone: '+1 555 0100', shippingAddress: '12 Main St\nSpringfield', note: 'Ring twice',
  lines: [
    { productId: 'p1', productName: 'Atlas', sku: 'A-1', unitPrice: 10, quantity: 2, lineTotal: 20 },
    { productId: 'p2', productName: 'Bookmark', sku: 'B-1', unitPrice: 2.5, quantity: 3, lineTotal: 7.5 },
  ],
  lastChangedAt: '2026-12-17T11:00:00Z', lastChangedBy,
});

describe('Orders', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [Orders], providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  async function render() {
    const fixture = TestBed.createComponent(Orders);
    fixture.detectChanges();
    http.expectOne('/api/tenant/orders').flush(list);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  async function openFirst(fixture: Awaited<ReturnType<typeof render>>['fixture'], page: HTMLElement, d = details('New', ['Confirmed', 'Cancelled'])) {
    page.querySelector<HTMLButtonElement>('button[aria-label="Open order 3"]')!.click();
    http.expectOne('/api/tenant/orders/o3').flush(d);
    await fixture.whenStable();
  }

  it('lists orders with customer, items, total and status, and counts them per status', async () => {
    const { page } = await render();
    const rows = page.querySelectorAll('tbody tr');
    expect(rows.length).toBe(3);
    expect(rows[0].textContent).toContain('#3');
    expect(rows[0].textContent).toContain('Sam Lee');
    expect(rows[0].textContent).toContain('27.50');
    expect(rows[0].querySelector('.pill')?.classList).toContain('solid'); // New stands out
    expect(rows[2].querySelector('.pill')?.classList).toContain('ended');
    const tabs = [...page.querySelectorAll('.tabs button')].map((b) => b.textContent!.trim());
    expect(tabs).toEqual(['All 3', 'New 1', 'Confirmed 0', 'Shipped 1', 'Delivered 0', 'Cancelled 1']);
  });

  it('filters by status, and searches by number, name or email', async () => {
    const { fixture, page } = await render();
    (page.querySelectorAll('.tabs button')[3] as HTMLButtonElement).click();
    await fixture.whenStable();
    expect([...page.querySelectorAll('tbody tr')].map((r) => r.querySelector('.name')?.textContent)).toEqual(['#2']);

    (page.querySelectorAll('.tabs button')[0] as HTMLButtonElement).click();
    const input = page.querySelector<HTMLInputElement>('input[type=search]')!;
    for (const [q, expected] of [['#1', ['#1']], ['sam', ['#3']], ['dana@', ['#2', '#1']]] as const) {
      input.value = q;
      input.dispatchEvent(new Event('input'));
      await fixture.whenStable();
      expect([...page.querySelectorAll('tbody tr')].map((r) => r.querySelector('.name')?.textContent)).toEqual(expected);
    }
  });

  it('opens an order with its customer, address, note and lines, and offers only its next steps', async () => {
    const { fixture, page } = await render();
    await openFirst(fixture, page);
    const drawer = page.querySelector('.drawer')!;
    expect(drawer.querySelector('h2')?.textContent).toBe('Order #3');
    expect(drawer.querySelector('a[href="mailto:sam@example.test"]')).not.toBeNull();
    expect(drawer.querySelector('a[href="tel:+1 555 0100"]')).not.toBeNull();
    expect(drawer.textContent).toContain('Ring twice');
    const cells = (r: Element) => [...r.children].map((c) => c.textContent!.replace(/\s+/g, ' ').trim()).join(' | ');
    expect([...drawer.querySelectorAll('.lines tbody tr')].map(cells)).toEqual([
      'AtlasSKU A-1 · 10.00 each | × 2 | 20.00',
      'BookmarkSKU B-1 · 2.50 each | × 3 | 7.50',
    ]);
    expect(cells(drawer.querySelector('.lines tfoot tr')!)).toBe('Total |  | 27.50');
    expect([...drawer.querySelectorAll('.drawer-actions button')].map((b) => b.textContent!.trim())).toEqual(['Confirm order', 'Cancel order']);
    expect(drawer.textContent).toContain('Last changed when it was placed');
  });

  it('moves the order on, then reloads it and the list', async () => {
    const { fixture, page } = await render();
    await openFirst(fixture, page);
    page.querySelector<HTMLButtonElement>('.drawer-actions button')!.click();
    const put = http.expectOne('/api/tenant/orders/o3/status');
    expect(put.request.method).toBe('PUT');
    expect(put.request.body).toEqual({ status: 'Confirmed' });
    put.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/tenant/orders/o3').flush(details('Confirmed', ['Shipped', 'Cancelled'], 'Karim Haddad'));
    http.expectOne('/api/tenant/orders').flush(list);
    await fixture.whenStable();
    const drawer = page.querySelector('.drawer')!;
    expect(drawer.querySelector('.pill')?.textContent).toBe('Confirmed');
    expect([...drawer.querySelectorAll('.drawer-actions button')].map((b) => b.textContent!.trim())).toEqual(['Mark as shipped', 'Cancel order']);
    expect(drawer.textContent).toContain('Last changed by Karim Haddad');
  });

  it('asks before cancelling, and sends nothing if the user says no', async () => {
    const { fixture, page } = await render();
    await openFirst(fixture, page);
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    page.querySelectorAll<HTMLButtonElement>('.drawer-actions button')[1].click();
    expect(confirm).toHaveBeenCalledWith("Cancel order #3? Its items go back into stock. This can't be undone.");
    http.expectNone('/api/tenant/orders/o3/status');
    confirm.mockRestore();
  });

  it('offers cancelling a shipped order as a return, and says to wait for the items', async () => {
    const { fixture, page } = await render();
    await openFirst(fixture, page, details('Shipped', ['Delivered', 'Cancelled']));
    const buttons = page.querySelectorAll<HTMLButtonElement>('.drawer-actions button');
    expect([...buttons].map((b) => b.textContent!.trim())).toEqual(['Mark as delivered', 'Cancel order']);
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    buttons[1].click();
    expect(confirm).toHaveBeenCalledWith("Cancel order #3? Do this once the returned items have arrived: they go back into stock. This can't be undone.");
    confirm.mockRestore();
  });

  it('shows why a change was refused and shows the order as it is now', async () => {
    const { fixture, page } = await render();
    await openFirst(fixture, page, details('Confirmed', ['Shipped', 'Cancelled']));
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    page.querySelectorAll<HTMLButtonElement>('.drawer-actions button')[1].click();
    http.expectOne('/api/tenant/orders/o3/status').flush({ detail: "A shipped order can't be marked cancelled." }, { status: 409, statusText: 'Conflict' });
    http.expectOne('/api/tenant/orders/o3').flush(details('Shipped', ['Delivered']));
    await fixture.whenStable();
    expect(page.querySelector('.drawer .error')?.textContent).toContain("A shipped order can't be marked cancelled.");
    expect([...page.querySelectorAll('.drawer-actions button')].map((b) => b.textContent!.trim())).toEqual(['Mark as delivered']);
  });
});
