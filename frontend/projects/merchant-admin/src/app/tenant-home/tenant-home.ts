import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { forkJoin } from 'rxjs';
import { RouterLink } from '@angular/router';
import { AuthService, errorMessage } from '../auth';
import { CurrentTenant } from '../tenant-layout/tenant-layout';

interface StaffMember {
  isActive: boolean;
}

interface Product {
  stockQuantity: number;
}

/** A tenant's dashboard at /{slug}. */
@Component({
  selector: 'app-tenant-home',
  imports: [RouterLink, DatePipe],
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

  protected readonly staff = signal<StaffMember[] | null>(null);
  protected readonly products = signal<Product[]>([]);
  protected readonly outOfStock = computed(() => this.products().filter((p) => p.stockQuantity === 0).length);
  protected readonly activeStaff = computed(() => this.staff()?.filter((s) => s.isActive).length ?? 0);
  protected readonly inactiveStaff = computed(() => (this.staff()?.length ?? 0) - this.activeStaff());
  protected readonly error = signal('');

  ngOnInit(): void {
    forkJoin({
      staff: this.http.get<StaffMember[]>('/api/tenant/staff'),
      products: this.http.get<Product[]>('/api/tenant/products'),
    }).subscribe({
      next: ({ staff, products }) => {
        this.products.set(products);
        this.staff.set(staff);
      },
      error: (err) => this.error.set(errorMessage(err)),
    });
  }
}
