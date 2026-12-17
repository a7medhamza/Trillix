import { DecimalPipe } from '@angular/common';
import { Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Basket } from '../basket';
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
  protected readonly imageUrl = imageUrl;
}
