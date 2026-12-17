import { DecimalPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, computed, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { imageUrl, StoreProductPage, storeUrl } from '../catalog';

const PAGE_SIZE = 24;

/** The store's front page: its products, with search and pages. */
@Component({
  selector: 'app-store-home',
  imports: [RouterLink, DecimalPipe],
  templateUrl: './store-home.html',
  styleUrl: './store-home.scss',
})
export class StoreHome {
  readonly slug = input.required<string>();
  protected readonly search = signal('');
  protected readonly page = signal(1);
  protected readonly products = httpResource<StoreProductPage>(() => ({
    url: `${storeUrl(this.slug())}/products`,
    params: { page: this.page(), pageSize: PAGE_SIZE, ...(this.search() && { search: this.search() }) },
  }));
  protected readonly pages = computed(() => Math.max(1, Math.ceil((this.products.value()?.total ?? 0) / PAGE_SIZE)));
  protected readonly placeholders = Array.from({ length: 8 }, (_, i) => i);
  protected readonly imageUrl = imageUrl;

  find(query: string): void {
    this.search.set(query.trim());
    this.page.set(1);
  }
}
