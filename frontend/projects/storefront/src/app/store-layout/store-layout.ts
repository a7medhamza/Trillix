import { HttpErrorResponse, httpResource } from '@angular/common/http';
import { afterNextRender, Component, computed, DOCUMENT, effect, inject, input, RESPONSE_INIT, signal } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { Basket } from '../basket';
import { imageUrl, StoreInfo, storeUrl } from '../catalog';

/** Header, page and footer around every page of one store, at /{slug}. */
@Component({
  selector: 'app-store-layout',
  imports: [RouterOutlet, RouterLink],
  templateUrl: './store-layout.html',
  styleUrl: './store-layout.scss',
})
export class StoreLayout {
  readonly slug = input.required<string>();
  protected readonly basket = inject(Basket);
  protected readonly store = httpResource<StoreInfo>(() => storeUrl(this.slug()));
  protected readonly missing = computed(() => (this.store.error() as HttpErrorResponse | undefined)?.status === 404);
  protected readonly imageUrl = imageUrl;
  protected readonly year = new Date().getFullYear();

  constructor() {
    // The basket lives in localStorage, so it is read after hydration: the server's HTML always has an empty one.
    const hydrated = signal(false);
    afterNextRender(() => hydrated.set(true));
    effect(() => hydrated() && this.basket.open(this.slug()));

    // The store's logo is its favicon, already in the server's HTML.
    const document = inject(DOCUMENT);
    effect(() => {
      const store = this.store.hasValue() ? this.store.value() : undefined;
      const icon = document.querySelector('link[rel="icon"]');
      if (!store || !icon) return;
      icon.setAttribute('href', store.logo ? imageUrl(store.logo) : 'favicon.ico');
      icon.removeAttribute('type'); // no longer always an .ico
    });

    // An unknown or closed store answers a real 404 when rendered on the server.
    const response = inject(RESPONSE_INIT, { optional: true });
    effect(() => {
      if (this.missing() && response) response.status = 404;
    });
  }
}
