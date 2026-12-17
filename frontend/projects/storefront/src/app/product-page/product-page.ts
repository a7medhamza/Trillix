import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse, httpResource } from '@angular/common/http';
import { Component, computed, effect, inject, input, RESPONSE_INIT, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Basket } from '../basket';
import { imageUrl, StoreProductDetails, storeUrl } from '../catalog';

/** One product: photos, description, price and Add to basket. */
@Component({
  selector: 'app-product-page',
  imports: [RouterLink, DecimalPipe],
  templateUrl: './product-page.html',
  styleUrl: './product-page.scss',
})
export class ProductPage {
  readonly slug = input.required<string>();
  readonly productSlug = input.required<string>();
  private readonly basket = inject(Basket);

  protected readonly product = httpResource<StoreProductDetails>(
    () => `${storeUrl(this.slug())}/products/${encodeURIComponent(this.productSlug())}`,
  );
  protected readonly missing = computed(() => (this.product.error() as HttpErrorResponse | undefined)?.status === 404);
  protected readonly photo = signal(0);
  protected readonly quantity = signal(1);
  protected readonly added = signal(false);
  protected readonly inBasket = computed(() => this.basket.lines().find((l) => l.productId === this.product.value()?.id)?.quantity ?? 0);
  /** How many more can go in the basket without passing the stock. */
  protected readonly room = computed(() => Math.max(0, (this.product.value()?.stockQuantity ?? 0) - this.inBasket()));
  protected readonly imageUrl = imageUrl;

  constructor() {
    // A removed or unknown product answers a real 404 when rendered on the server.
    const response = inject(RESPONSE_INIT, { optional: true });
    effect(() => {
      if (this.missing() && response) response.status = 404;
    });
  }

  add(): void {
    const p = this.product.value();
    if (!p || this.room() === 0) return;
    const quantity = Math.min(Math.max(1, Math.floor(this.quantity())), this.room());
    this.basket.add({ productId: p.id, productSlug: p.slug, name: p.name, price: p.price, image: p.images[0] ?? null, stockQuantity: p.stockQuantity }, quantity);
    this.quantity.set(1);
    this.added.set(true);
  }
}
