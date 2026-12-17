import { isPlatformBrowser } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Injectable, PLATFORM_ID, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { StoreProductDetails, storeUrl } from './catalog';

/** One product in the basket, with what the shopper saw when adding it. Prices are checked again at checkout. */
export interface BasketLine {
  productId: string;
  productSlug: string;
  name: string;
  price: number;
  image: string | null;
  quantity: number;
  maxQuantity: number; // the stock when it was added
}

export type BasketProduct = Omit<BasketLine, 'quantity' | 'maxQuantity'> & { stockQuantity: number };

/** Each line's product as the store has it now, by product id: null when no longer sold, undefined when it couldn't be checked. */
export type CurrentProducts = Map<string, BasketProduct | null | undefined>;

/** Asks the store for every line's product, all at once. */
export async function currentProducts(http: HttpClient, storeSlug: string, lines: BasketLine[]): Promise<CurrentProducts> {
  const found = await Promise.all(
    lines.map((l) =>
      firstValueFrom(http.get<StoreProductDetails>(`${storeUrl(storeSlug)}/products/${encodeURIComponent(l.productSlug)}`)).then(
        (p): [string, BasketProduct] => [
          l.productId,
          { productId: p.id, productSlug: p.slug, name: p.name, price: p.price, image: p.images[0] ?? null, stockQuantity: p.stockQuantity },
        ],
        // 404: no longer sold. Any other failure: unknown; the server checks again when the order is placed.
        (e: HttpErrorResponse): [string, null | undefined] => [l.productId, e.status === 404 ? null : undefined],
      ),
    ),
  );
  return new Map(found);
}

const KEY_PREFIX = 'trillix.basket.';

/**
 * The shopper's basket for the store being visited, kept in this browser's localStorage (one basket per store).
 * Nothing is stored on the server until the order is placed. On the server-side render it is always empty.
 */
@Injectable({ providedIn: 'root' })
export class Basket {
  private readonly browser = isPlatformBrowser(inject(PLATFORM_ID));
  private store = '';

  readonly lines = signal<BasketLine[]>([]);
  /** False until the basket was read in the browser: pages show a placeholder instead of "empty". */
  readonly loaded = signal(false);
  readonly count = computed(() => this.lines().reduce((n, l) => n + l.quantity, 0));
  // Rounded to cents: 0.1 + 0.2 must show 0.30.
  readonly total = computed(() => Math.round(this.lines().reduce((t, l) => t + l.price * 100 * l.quantity, 0)) / 100);

  constructor() {
    // Another tab of the same store changed the basket.
    if (this.browser) addEventListener('storage', (e) => e.key === KEY_PREFIX + this.store && this.lines.set(this.read()));
  }

  /** Loads the basket of the store being visited. */
  open(storeSlug: string): void {
    this.store = storeSlug;
    this.lines.set(this.read());
    this.loaded.set(this.browser);
  }

  /** Adds to the line of this product, or creates it; never more than the stock. Returns the quantity now in the basket. */
  add(product: BasketProduct, quantity = 1): number {
    const existing = this.lines().find((l) => l.productId === product.productId);
    const max = product.stockQuantity;
    const next = Math.min((existing?.quantity ?? 0) + quantity, max);
    const { stockQuantity: _, ...seen } = product;
    const line: BasketLine = { ...seen, quantity: next, maxQuantity: max };
    this.save(existing ? this.lines().map((l) => (l === existing ? line : l)) : [...this.lines(), line]);
    return next;
  }

  /** Sets a line's quantity; 0 or less removes it. */
  setQuantity(productId: string, quantity: number): void {
    if (quantity <= 0) return this.remove(productId);
    this.save(this.lines().map((l) => (l.productId === productId ? { ...l, quantity: Math.min(Math.floor(quantity), l.maxQuantity) } : l)));
  }

  remove(productId: string): void {
    this.save(this.lines().filter((l) => l.productId !== productId));
  }

  /**
   * Brings the lines in step with the store's products as they are now (null: no longer sold; missing: not checked)
   * and returns what changed, in words for the shopper.
   */
  reconcile(current: CurrentProducts): string[] {
    const notes: string[] = [];
    const lines = this.lines().flatMap((l) => {
      const p = current.get(l.productId);
      if (p === undefined) return [l];
      if (p === null) return notes.push(`“${l.name}” is no longer sold and was removed.`), [];
      if (p.stockQuantity === 0) return notes.push(`“${p.name}” is out of stock and was removed.`), [];
      const quantity = Math.min(l.quantity, p.stockQuantity);
      if (quantity < l.quantity) notes.push(`Only ${quantity} of “${p.name}” left: your quantity was lowered.`);
      if (p.price !== l.price) notes.push(`The price of “${p.name}” changed from ${l.price.toFixed(2)} to ${p.price.toFixed(2)}.`);
      return [{ ...l, name: p.name, price: p.price, image: p.image, quantity, maxQuantity: p.stockQuantity }];
    });
    this.save(lines);
    return notes;
  }

  clear(): void {
    this.save([]);
  }

  private save(lines: BasketLine[]): void {
    this.lines.set(lines.filter((l) => l.quantity > 0));
    if (this.browser && this.store) localStorage.setItem(KEY_PREFIX + this.store, JSON.stringify(this.lines()));
  }

  // Whatever is in storage was written by this page, but the shopper can edit it: keep only well-formed lines.
  private read(): BasketLine[] {
    if (!this.browser || !this.store) return [];
    try {
      const data: unknown = JSON.parse(localStorage.getItem(KEY_PREFIX + this.store) ?? '[]');
      return Array.isArray(data) ? data.filter(isLine) : [];
    } catch {
      return [];
    }
  }
}

function isLine(l: unknown): l is BasketLine {
  const x = l as BasketLine;
  return (
    typeof x === 'object' && x !== null &&
    typeof x.productId === 'string' && typeof x.productSlug === 'string' && typeof x.name === 'string' &&
    typeof x.price === 'number' && x.price >= 0 &&
    Number.isInteger(x.quantity) && x.quantity > 0 && Number.isInteger(x.maxQuantity) && x.quantity <= x.maxQuantity
  );
}
