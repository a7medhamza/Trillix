import { DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Basket, BasketLine, currentProducts, CurrentProducts } from '../basket';
import { imageUrl } from '../catalog';

/** The shopper's basket for this store. */
@Component({
  selector: 'app-basket-page',
  imports: [RouterLink, DecimalPipe],
  templateUrl: './basket-page.html',
  styleUrl: './basket-page.scss',
})
export class BasketPage {
  readonly slug = input.required<string>();
  protected readonly basket = inject(Basket);
  private readonly http = inject(HttpClient);
  protected readonly imageUrl = imageUrl;

  /** The store's stock as it is now; filled once the basket is read in the browser. */
  private readonly current = signal<CurrentProducts>(new Map());
  /** Lines the store can't sell in that quantity. They update as the shopper changes the basket. */
  protected readonly blocked = computed(() => this.basket.lines().filter((l) => this.problem(l) !== null).length);

  constructor() {
    let checked = false;
    effect(() => {
      if (this.basket.loaded() && !checked) {
        checked = true;
        untracked(async () => this.current.set(await currentProducts(this.http, this.slug(), this.basket.lines())));
      }
    });
  }

  /** What's wrong with this line's quantity, or null when the store has enough (or couldn't be asked). */
  protected problem(l: BasketLine): string | null {
    const p = this.current().get(l.productId);
    if (p === undefined) return null;
    if (p === null) return 'No longer available: remove it to order.';
    if (p.stockQuantity === 0) return 'Out of stock: remove it to order.';
    if (p.stockQuantity < l.quantity) return `Only ${p.stockQuantity} left: lower the quantity to order.`;
    return null;
  }

  /** The most the shopper can choose: the stock now when known, else the stock when it was added. */
  protected max(l: BasketLine): number {
    return this.current().get(l.productId)?.stockQuantity || l.maxQuantity;
  }
}
