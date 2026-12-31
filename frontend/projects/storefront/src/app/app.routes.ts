import { Routes } from '@angular/router';
import { BasketPage } from './basket-page/basket-page';
import { CheckoutPage } from './checkout-page/checkout-page';
import { NotFound } from './not-found/not-found';
import { OrderPage } from './order-page/order-page';
import { ProductPage } from './product-page/product-page';
import { StoreHome } from './store-home/store-home';
import { StoreLayout } from './store-layout/store-layout';

// Each store lives at /{slug} (subdomains come later). Slugs are unique, and reserved words can't be slugs.
export const routes: Routes = [
  {
    path: ':slug',
    component: StoreLayout,
    children: [
      { path: '', component: StoreHome, title: 'Shop' },
      { path: 'p/:productSlug', component: ProductPage, title: 'Product' },
      { path: 'basket', component: BasketPage, title: 'Basket' },
      { path: 'checkout', component: CheckoutPage, title: 'Checkout' },
      { path: 'orders/:token', component: OrderPage, title: 'Your order' },
    ],
  },
  { path: '**', component: NotFound, title: 'Not found' },
];
