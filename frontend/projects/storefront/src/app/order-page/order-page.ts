import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import { Component, computed, effect, inject, input, RESPONSE_INIT, signal } from '@angular/core';
import { Meta } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { firstValueFrom, Observable } from 'rxjs';
import { storeUrl, TrackedOrder } from '../catalog';

/** /{slug}/orders/{token}: the customer's private link to follow their order, confirm it or change its address while it is new, and cancel it until it ships. */
@Component({
  selector: 'app-order-page',
  imports: [RouterLink, DecimalPipe, DatePipe],
  templateUrl: './order-page.html',
  styleUrl: './order-page.scss',
})
export class OrderPage {
  readonly slug = input.required<string>();
  readonly token = input.required<string>();
  private readonly http = inject(HttpClient);
  private readonly url = computed(() => `${storeUrl(this.slug())}/orders/${encodeURIComponent(this.token())}`);

  protected readonly order = httpResource<TrackedOrder>(() => this.url());
  protected readonly missing = computed(() => (this.order.error() as HttpErrorResponse | undefined)?.status === 404);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly notice = signal('');

  constructor() {
    inject(Meta).updateTag({ name: 'robots', content: 'noindex' }); // a private link must not end up in a search engine
    const response = inject(RESPONSE_INIT, { optional: true });
    effect(() => {
      if (this.missing() && response) response.status = 404;
    });
  }

  cancel(number: number): void {
    if (confirm(`Cancel order #${number}? This can't be undone.`)) this.change('cancel');
  }

  change(action: 'confirm' | 'cancel'): Promise<boolean> {
    return this.send(this.http.post(`${this.url()}/${action}`, null), `Your order couldn't be ${action === 'confirm' ? 'confirmed' : 'cancelled'}.`);
  }

  async changeAddress(form: HTMLFormElement): Promise<void> {
    const shippingAddress = String(new FormData(form).get('shippingAddress') ?? '');
    if (await this.send(this.http.put(`${this.url()}/address`, { shippingAddress }), "Your address couldn't be changed.")) {
      form.reset();
      this.notice.set('Your delivery address was changed.');
    }
  }

  /** Sends a change, then shows where the order is now, whoever moved it. Answers whether it worked. */
  private async send(request: Observable<unknown>, failure: string): Promise<boolean> {
    if (this.busy()) return false;
    this.busy.set(true);
    this.error.set('');
    this.notice.set('');
    try {
      await firstValueFrom(request);
      return true;
    } catch (e) {
      const { status, error } = e as HttpErrorResponse;
      this.error.set((status === 400 || status === 409) && error?.detail ? error.detail : `${failure} Please try again.`);
      return false;
    } finally {
      this.busy.set(false);
      this.order.reload();
    }
  }
}
