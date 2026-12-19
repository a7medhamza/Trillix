import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { CurrentTenant } from '../tenant-layout/tenant-layout';
import { Dashboard, TenantHome } from './tenant-home';

const day = (date: string, orders = 0, revenue = 0) => ({ date, orders, revenue });
const quiet: Dashboard = {
  revenue: 0, orders: 0, averageOrder: 0, newOrders: 0, toShip: 0,
  products: 3, outOfStock: 0, lowStock: 0, activeStaff: 2, inactiveStaff: 0,
  sales: [day('2026-12-17'), day('2026-12-18'), day('2026-12-19')], recentOrders: [], runningLow: [],
};
const busy: Dashboard = {
  ...quiet,
  revenue: 39, orders: 3, averageOrder: 13, newOrders: 2, toShip: 1, outOfStock: 1, lowStock: 1, inactiveStaff: 1,
  sales: [day('2026-12-17', 1, 27.5), day('2026-12-18'), day('2026-12-19', 2, 11.5)],
  recentOrders: [{ id: 'o3', number: 3, status: 'New', customerName: 'Sam Lee', items: 1, total: 9, createdAt: '2026-12-19T10:00:00Z' }],
  runningLow: [{ id: 'z', name: 'Zine', sku: 'Z-1', stockQuantity: 0 }, { id: 'a', name: 'Atlas', sku: 'A-1', stockQuantity: 3 }],
};

describe('TenantHome', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [TenantHome],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), CurrentTenant],
    });
  });

  async function render(data: Dashboard, tenantActive = true) {
    TestBed.inject(CurrentTenant).tenant.set({ id: '1', name: 'Shop Ltd', slug: 'shop', isActive: tenantActive });
    const fixture = TestBed.createComponent(TenantHome);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne('/api/tenant/dashboard').flush(data);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the last 30 days in figures, and a bar per day scaled to the best day', async () => {
    const page = await render(busy);
    expect([...page.querySelectorAll('.stat .value')].map((v) => v.textContent)).toEqual(['39.00', '3', '13.00', '3']);
    const bars = [...page.querySelectorAll<HTMLElement>('.bar')].map((b) => b.style.height);
    expect(bars).toEqual(['100%', '0%', '41.8182%']);
    expect(page.querySelector('.day')!.getAttribute('aria-label')).toBe('Thu 17 Dec: 1 order, 27.50');
    expect(page.querySelectorAll('details tbody tr').length).toBe(3);
  });

  it('points to orders to handle, stock problems and deactivated staff', async () => {
    const page = await render(busy);
    expect([...page.querySelectorAll('.alert')].map((a) => a.textContent!.trim())).toEqual([
      '2new orders to confirm', '1confirmed order to ship', '1product out of stock', '1product running low', '1deactivated staff account',
    ]);
    expect(page.querySelector('[aria-labelledby="recent-title"] tbody th')!.textContent).toContain('#3 Sam Lee');
    expect([...page.querySelectorAll('.low')].map((l) => l.textContent!.replace(/\s+/g, ' ').trim())).toEqual([
      'Zine · Z-1Out of stock', 'Atlas · A-13 left',
    ]);
  });

  it('says when nothing needs attention, and when there are no orders yet', async () => {
    const page = await render(quiet);
    expect(page.textContent).toContain('Nothing needs your attention.');
    expect(page.textContent).toContain('No orders yet.');
    expect([...page.querySelectorAll<HTMLElement>('.bar')].every((b) => b.style.height === '0%')).toBe(true);
  });

  it('warns about an inactive store', async () => {
    const page = await render(quiet, false);
    expect(page.querySelector('.alert')?.textContent).toContain('inactive');
    expect(page.textContent).not.toContain('Nothing needs your attention.');
  });
});
