import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService, errorMessage } from '../auth';
import { CurrentTenant } from '../tenant-layout/tenant-layout';

/** GET /api/tenant/dashboard. Sales cover the last 30 days and leave cancelled orders out. */
export interface Dashboard {
  revenue: number;
  orders: number;
  averageOrder: number;
  newOrders: number;
  toShip: number;
  products: number;
  outOfStock: number;
  lowStock: number;
  activeStaff: number;
  inactiveStaff: number;
  sales: { date: string; orders: number; revenue: number }[];
  recentOrders: { id: string; number: number; status: string; customerName: string; items: number; total: number; createdAt: string }[];
  runningLow: { id: string; name: string; sku: string; stockQuantity: number }[];
}

/** A tenant's dashboard at /{slug}. */
@Component({
  selector: 'app-tenant-home',
  imports: [RouterLink, DatePipe, DecimalPipe],
  templateUrl: './tenant-home.html',
  styleUrl: './tenant-home.scss',
  host: { class: 'content' },
})
export class TenantHome implements OnInit {
  private readonly http = inject(HttpClient);

  protected readonly tenant = inject(CurrentTenant).tenant;
  protected readonly firstName = inject(AuthService).claims().name?.split(' ')[0] ?? '';
  protected readonly today = new Date();
  protected readonly greeting = ['Good morning', 'Good afternoon', 'Good evening'][
    this.today.getHours() < 12 ? 0 : this.today.getHours() < 18 ? 1 : 2
  ];

  protected readonly data = signal<Dashboard | null>(null);
  protected readonly error = signal('');
  /** Bar heights as a share of the best day; a day with sales stays visible however small. */
  protected readonly bars = computed(() => {
    const sales = this.data()?.sales ?? [];
    const top = Math.max(...sales.map((d) => d.revenue), 0);
    return sales.map((d) => ({ ...d, height: top === 0 || d.revenue === 0 ? 0 : Math.max(2, (d.revenue / top) * 100) }));
  });
  protected readonly best = computed(() => Math.max(...this.bars().map((d) => d.revenue), 0));
  protected readonly calm = computed(() => {
    const d = this.data();
    return !!d && this.tenant()?.isActive !== false && !d.newOrders && !d.toShip && !d.outOfStock && !d.lowStock && !d.inactiveStaff;
  });

  ngOnInit(): void {
    this.http.get<Dashboard>('/api/tenant/dashboard').subscribe({
      next: (d) => this.data.set(d),
      error: (err) => this.error.set(errorMessage(err)),
    });
  }
}
