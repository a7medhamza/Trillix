import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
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
  /** Sent back on save: the server refuses it if the product changed since (a sale, another edit). */
  rowVersion: string;
}

type Tab = 'all' | 'active' | 'inactive' | 'out';

// The server takes the tenant from the token.
const API = '/api/tenant/products';
/** Same limit as the server's ProductService.MaxImagesPerProduct. */
export const MAX_PHOTOS = 10;

/** A photo picked for a new product, with a preview URL to revoke once it is gone. */
interface PickedPhoto {
  file: File;
  url: string;
}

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

  /** Editing: the product's photos, updated by each photo change without touching the form or its row version. */
  protected readonly images = signal<ProductImage[]>([]);
  /** Adding: photos picked so far; the first becomes the main one. */
  protected readonly picked = signal<PickedPhoto[]>([]);
  protected readonly photoCount = computed(() => (this.editing() ? this.images().length : this.picked().length));
  protected readonly maxPhotos = MAX_PHOTOS;
  protected readonly mediaUrl = (fileName: string) => `/media/products/${fileName}`;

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
    this.clearPicked();
    this.fill('', '', null, 0, '', true);
    this.drawerOpen.set(true);
  }

  /** The list has no description or history: load the full product for the drawer. */
  edit(p: Product): void {
    this.error.set('');
    this.http.get<ProductDetails>(`${API}/${p.id}`).subscribe({
      next: (d) => {
        this.editing.set(d);
        this.images.set(d.images);
        this.fill(d.name, d.sku, d.price, d.stockQuantity, d.description ?? '', d.isActive);
        this.drawerOpen.set(true);
      },
      error: (err) => this.error.set(errorMessage(err)),
    });
  }

  close(): void {
    this.clearPicked();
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
      ...(id ? { rowVersion: this.editing()!.rowVersion } : {}),
    };
    if (!id && this.picked().length === 0) {
      this.error.set('Add at least one photo.');
      return;
    }
    const request = id ? this.http.put(`${API}/${id}`, body) : this.http.post(API, this.newProductForm(body));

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

  /** Adding: keep the picked files to send with the form. Editing: upload them now. */
  pick(input: HTMLInputElement): void {
    const files = [...(input.files ?? [])];
    input.value = '';
    if (files.length === 0) return;
    if (this.photoCount() + files.length > MAX_PHOTOS) {
      this.error.set(`A product can have at most ${MAX_PHOTOS} photos.`);
      return;
    }
    this.error.set('');
    const product = this.editing();
    if (!product) {
      this.picked.update((list) => [...list, ...files.map((file) => ({ file, url: URL.createObjectURL(file) }))]);
      return;
    }
    const form = new FormData();
    for (const file of files) form.append('images', file);
    this.photoChange(this.http.post<ProductImage[]>(`${API}/${product.id}/images`, form));
  }

  unpick(photo: PickedPhoto): void {
    URL.revokeObjectURL(photo.url);
    this.picked.update((list) => list.filter((p) => p !== photo));
  }

  makeMain(image: ProductImage): void {
    this.photoChange(this.http.put<ProductImage[]>(`${API}/${this.editing()!.id}/images/${image.id}/primary`, {}));
  }

  deletePhoto(image: ProductImage): void {
    if (!confirm('Delete this photo? Shoppers will no longer see it.')) return;
    this.photoChange(this.http.delete<ProductImage[]>(`${API}/${this.editing()!.id}/images/${image.id}`));
  }

  /** Photo changes answer with the photos as they are now; the form keeps what was typed. */
  private photoChange(request: Observable<ProductImage[]>): void {
    this.busy.set(true);
    this.error.set('');
    request.subscribe({
      next: (images) => {
        this.busy.set(false);
        this.images.set(images);
        this.load();
      },
      error: (err) => {
        this.busy.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }

  /** The new product as a form: its fields and its photos go in one request. */
  private newProductForm(fields: Record<string, string | number | boolean>): FormData {
    const form = new FormData();
    for (const [name, value] of Object.entries(fields)) form.append(name, String(value));
    for (const photo of this.picked()) form.append('images', photo.file);
    return form;
  }

  private clearPicked(): void {
    for (const photo of this.picked()) URL.revokeObjectURL(photo.url);
    this.picked.set([]);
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
