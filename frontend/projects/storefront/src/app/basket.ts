import { isPlatformBrowser } from '@angular/common';
import { computed, inject, Injectable, PLATFORM_ID, signal } from '@angular/core';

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
