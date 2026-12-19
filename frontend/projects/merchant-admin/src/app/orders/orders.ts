import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { errorMessage } from '../auth';

type Status = 'New' | 'Confirmed' | 'Shipped' | 'Delivered' | 'Cancelled';

interface OrderRow {
  id: string;
  number: number;
  status: Status;
  customerName: string;
  customerEmail: string;
  items: number;
  total: number;
  createdAt: string;
}

interface OrderLine {
  productId: string;
  productName: string;
  sku: string;
  unitPrice: number;
  quantity: number;
  lineTotal: number;
}

interface OrderDetails extends Omit<OrderRow, 'items'> {
  nextStatuses: Status[];
  customerPhone: string | null;
  shippingAddress: string;
  note: string | null;
  lines: OrderLine[];
  lastChangedAt: string;
  lastChangedBy: string | null;
}

type Tab = 'all' | Status;

// The server takes the tenant from the token.
const API = '/api/tenant/orders';

/** The button that moves an order to each status. */
const ACTIONS: Record<Status, string> = {
  New: 'Back to new',
  Confirmed: 'Confirm order',
  Shipped: 'Mark as shipped',
  Delivered: 'Mark as delivered',
  Cancelled: 'Cancel order',
};

/** A tenant's orders at /{slug}/orders: tabs per status, a list, and a drawer to work through one order. */
@Component({
  selector: 'app-orders',
  imports: [FormsModule, DecimalPipe, DatePipe],
  templateUrl: './orders.html',
  styleUrl: './orders.scss',
  host: { class: 'content' },
})
export class Orders implements OnInit {
  private readonly http = inject(HttpClient);

  protected readonly orders = signal<OrderRow[]>([]);
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected readonly tab = signal<Tab>('all');
  protected readonly search = signal('');
  protected readonly tabs = computed(() =>
    (['all', 'New', 'Confirmed', 'Shipped', 'Delivered', 'Cancelled'] as Tab[]).map((id) => ({
      id,
      label: id === 'all' ? 'All' : id,
      count: this.orders().filter((o) => id === 'all' || o.status === id).length,
    })),
  );
  protected readonly visible = computed(() => {
    const q = this.search().trim().toLowerCase().replace(/^#/, '');
    return this.orders().filter(
      (o) =>
        (this.tab() === 'all' || o.status === this.tab()) &&
        (!q || String(o.number) === q || o.customerName.toLowerCase().includes(q) || o.customerEmail.toLowerCase().includes(q)),
    );
  });

  /** The order open in the drawer. */
  protected readonly selected = signal<OrderDetails | null>(null);
  protected readonly actions = ACTIONS;

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.http.get<OrderRow[]>(API).subscribe({
      next: (list) => {
        this.orders.set(list);
        this.loading.set(false);
      },
      error: (err) => {
        this.loading.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }

  /** Loads the order into the drawer; keepError when reloading it to show why a change was refused. */
  open(id: string, keepError = false): void {
    if (!keepError) this.error.set('');
    this.http.get<OrderDetails>(`${API}/${id}`).subscribe({
      next: (d) => this.selected.set(d),
      error: (err) => this.error.set(errorMessage(err)),
    });
  }

  close(): void {
    this.selected.set(null);
    this.error.set('');
  }

  move(status: Status): void {
    const order = this.selected();
    if (!order) return;
    const back = order.status === 'Shipped' ? 'Do this once the returned items have arrived: they go back into stock.' : 'Its items go back into stock.';
    if (status === 'Cancelled' && !confirm(`Cancel order #${order.number}? ${back} This can't be undone.`)) return;

    this.busy.set(true);
    this.error.set('');
    this.http.put(`${API}/${order.id}/status`, { status }).subscribe({
      next: () => {
        this.busy.set(false);
        this.open(order.id); // new status, next steps and "last changed"
        this.load();
      },
      error: (err) => {
        this.busy.set(false);
        this.error.set(errorMessage(err));
        this.open(order.id, true); // someone else may have moved it: show where it is now
      },
    });
  }
}
