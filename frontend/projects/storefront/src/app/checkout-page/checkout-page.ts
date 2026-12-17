import { DecimalPipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Basket, currentProducts } from '../basket';
import { PlacedOrder, storeUrl } from '../catalog';

/** Guest checkout: who and where to deliver, then place the order (paid on delivery). */
@Component({
  selector: 'app-checkout-page',
  imports: [RouterLink, DecimalPipe],
  templateUrl: './checkout-page.html',
  styleUrl: './checkout-page.scss',
})
export class CheckoutPage {
  readonly slug = input.required<string>();
  protected readonly basket = inject(Basket);
  private readonly http = inject(HttpClient);

  protected readonly checking = signal(false);
  protected readonly notes = signal<string[]>([]);
  protected readonly sending = signal(false);
  protected readonly error = signal('');
  protected readonly placed = signal<PlacedOrder | null>(null);

  constructor() {
    // Once the basket is read in the browser, check it against the store's prices and stock as they are now.
    let checked = false;
    effect(() => {
      if (this.basket.loaded() && !checked) {
        checked = true;
        untracked(() => this.check());
      }
    });
  }

  async place(form: HTMLFormElement): Promise<void> {
    if (this.sending() || this.basket.count() === 0) return;
    const data = new FormData(form);
    const text = (name: string) => String(data.get(name) ?? '');
    this.sending.set(true);
    this.error.set('');
    try {
      const order = await firstValueFrom(
        this.http.post<PlacedOrder>(`${storeUrl(this.slug())}/orders`, {
          customerName: text('customerName'),
          customerEmail: text('customerEmail'),
          customerPhone: text('customerPhone'),
          shippingAddress: text('shippingAddress'),
          note: text('note'),
          lines: this.basket.lines().map((l) => ({ productId: l.productId, quantity: l.quantity, unitPrice: l.price })),
        }),
      );
      this.basket.clear();
      this.placed.set(order);
    } catch (e) {
      const { status, error } = e as HttpErrorResponse;
      const detail: string | undefined = error?.detail;
      this.error.set(
        status === 429 ? 'Too many orders were sent from your connection. Please wait a minute and try again.'
        : (status === 400 || status === 409) && detail ? detail
        : "Your order couldn't be sent. Please try again.",
      );
      // The store changed under the shopper (price, stock, product removed): show the basket as it is now.
      if (status === 409) await this.check();
    } finally {
      this.sending.set(false);
    }
  }

  private async check(): Promise<void> {
    const lines = this.basket.lines();
    if (lines.length === 0) return;
    this.checking.set(true);
    this.notes.set(this.basket.reconcile(await currentProducts(this.http, this.slug(), lines)));
    this.checking.set(false);
  }
}
