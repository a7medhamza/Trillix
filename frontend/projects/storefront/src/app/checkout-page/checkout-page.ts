import { DecimalPipe } from '@angular/common';
import { Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Basket } from '../basket';

/** Guest checkout: who and where to deliver, then place the order. Fields match the Orders table. */
@Component({
  selector: 'app-checkout-page',
  imports: [RouterLink, DecimalPipe],
  templateUrl: './checkout-page.html',
  styleUrl: './checkout-page.scss',
})
export class CheckoutPage {
  readonly slug = input.required<string>();
  protected readonly basket = inject(Basket);
  // shortcut: the form doesn't send anything until POST /api/stores/{slug}/orders exists (MVP issues 6 and 7).
}
