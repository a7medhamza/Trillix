import { Routes } from '@angular/router';
import { Activate } from './activate/activate';
import { superAdminGuard, tenantGuard } from './auth';
import { Login } from './login/login';
import { Orders } from './orders/orders';
import { Products } from './products/products';
import { Staff } from './staff/staff';
import { TenantHome } from './tenant-home/tenant-home';
import { TenantLayout } from './tenant-layout/tenant-layout';
import { Tenants } from './tenants/tenants';

export const routes: Routes = [
  // Platform console. These paths are reserved tenant slugs on the server.
  { path: 'login', component: Login },
  { path: 'tenants', component: Tenants, canActivate: [superAdminGuard] },
  { path: '', pathMatch: 'full', redirectTo: 'tenants' },
  // Each tenant's administration at /{slug}, inside the sidebar layout.
  { path: ':slug/login', component: Login },
  { path: ':slug/activate/:token', component: Activate },
  {
    path: ':slug',
    component: TenantLayout,
    canActivate: [tenantGuard],
    children: [
      { path: '', component: TenantHome },
      { path: 'staff', component: Staff },
      { path: 'products', component: Products },
      { path: 'orders', component: Orders },
    ],
  },
  { path: '**', redirectTo: 'tenants' },
];
