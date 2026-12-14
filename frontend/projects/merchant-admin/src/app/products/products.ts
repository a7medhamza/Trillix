import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { errorMessage } from '../auth';

interface ProductImage {
  id: string;
  fileName: string;
  isPrimary: boolean;
}

interface Product {
  id: string;
  name: string;
  sku: string;
  price: number;
  stockQuantity: number;
  isActive: boolean;
  images: ProductImage[];
}

interface ProductDetails extends Product {
  description: string | null;
  lastChangedAt: string;
  lastChangedBy: string | null;
}

type Tab = 'all' | 'active' | 'inactive' | 'out';

// The server takes the tenant from the token.
const API = '/api/tenant/products';

/** A tenant's catalog at /{slug}/products: tabs, a list, and a drawer to add or edit. */
@Component({
  selector: 'app-products',
  imports: [FormsModule, DecimalPipe, DatePipe],
  templateUrl: './products.html',
  styleUrl: './products.scss',
  host: { class: 'content' },
})
export class Products implements OnInit {
  private readonly http = inject(HttpClient);

  protected readonly products = signal<Product[]>([]);
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected readonly tab = signal<Tab>('all');
  protected readonly search = signal('');
  private readonly inTab: Record<Tab, (p: Product) => boolean> = {
    all: () => true,
    active: (p) => p.isActive,
    inactive: (p) => !p.isActive,
    out: (p) => p.stockQuantity === 0,
  };
  protected readonly tabs = computed(() =>
    (
      [
        ['all', 'All'],
        ['active', 'Active'],
        ['inactive', 'Inactive'],
        ['out', 'Out of stock'],
      ] as [Tab, string][]
    ).map(([id, label]) => ({ id, label, count: this.products().filter(this.inTab[id]).length })),
  );
  protected readonly visible = computed(() => {
    const q = this.search().trim().toLowerCase();
    return this.products().filter(
      (p) => this.inTab[this.tab()](p) && (!q || p.name.toLowerCase().includes(q) || p.sku.toLowerCase().includes(q)),
    );
  });

  /** The drawer is open when adding (editing null) or editing. */
  protected readonly drawerOpen = signal(false);
  protected readonly editing = signal<ProductDetails | null>(null);
  protected readonly name = signal('');
  protected readonly sku = signal('');
  protected readonly price = signal<number | null>(null);
  protected readonly stock = signal<number | null>(0);
  protected readonly description = signal('');
  protected readonly isActive = signal(true);
  protected readonly photo = computed(() => {
    const images = this.editing()?.images ?? [];
    const image = images.find((i) => i.isPrimary) ?? images[0];
    return image ? `/media/products/${image.fileName}` : null;
  });

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.http.get<Product[]>(API).subscribe({
      next: (list) => {
        this.products.set(list);
        this.loading.set(false);
      },
      error: (err) => {
        this.loading.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }

  add(): void {
    this.editing.set(null);
    this.fill('', '', null, 0, '', true);
    this.drawerOpen.set(true);
  }

  /** The list has no description or history: load the full product for the drawer. */
  edit(p: Product): void {
    this.error.set('');
    this.http.get<ProductDetails>(`${API}/${p.id}`).subscribe({
      next: (d) => {
        this.editing.set(d);
        this.fill(d.name, d.sku, d.price, d.stockQuantity, d.description ?? '', d.isActive);
        this.drawerOpen.set(true);
      },
      error: (err) => this.error.set(errorMessage(err)),
    });
  }

  close(): void {
    this.drawerOpen.set(false);
    this.editing.set(null);
    this.error.set('');
  }

  save(): void {
    const id = this.editing()?.id;
    const body = {
      name: this.name(),
      sku: this.sku(),
      price: this.price() ?? 0,
      stockQuantity: this.stock() ?? 0,
      description: this.description(),
      isActive: this.isActive(),
    };
    const request = id ? this.http.put(`${API}/${id}`, body) : this.http.post(API, body);

    this.busy.set(true);
    this.error.set('');
    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.close();
        this.load();
      },
      error: (err) => {
        this.busy.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }

  remove(): void {
    const product = this.editing();
    if (!product || !confirm(`Delete "${product.name}"? Its SKU cannot be reused afterwards.`)) return;
    this.http.delete(`${API}/${product.id}`).subscribe({
      next: () => {
        this.close();
        this.load();
      },
      error: (err) => this.error.set(errorMessage(err)),
    });
  }

  upload(input: HTMLInputElement): void {
    const product = this.editing();
    const file = input.files?.[0];
    if (!product || !file) return;
    const form = new FormData();
    form.append('file', file);

    this.busy.set(true);
    this.error.set('');
    this.http.post(`${API}/${product.id}/images`, form).subscribe({
      next: () => {
        this.busy.set(false);
        input.value = '';
        this.edit(product); // reload the photo and "last changed"
        this.load();
      },
      error: (err) => {
        this.busy.set(false);
        input.value = '';
        this.error.set(errorMessage(err));
      },
    });
  }

  private fill(name: string, sku: string, price: number | null, stock: number, description: string, isActive: boolean): void {
    this.name.set(name);
    this.sku.set(sku);
    this.price.set(price);
    this.stock.set(stock);
    this.description.set(description);
    this.isActive.set(isActive);
    this.error.set('');
  }
}
