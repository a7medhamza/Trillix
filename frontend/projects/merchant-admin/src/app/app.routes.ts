import { Routes } from '@angular/router';
import { superAdminGuard, tenantGuard } from './auth';
import { Login } from './login/login';
import { Staff } from './staff/staff';
import { TenantHome } from './tenant-home/tenant-home';
import { Tenants } from './tenants/tenants';

export const routes: Routes = [
  // Platform console. These paths are reserved tenant slugs on the server.
  { path: 'login', component: Login },
  { path: 'tenants', component: Tenants, canActivate: [superAdminGuard] },
  { path: '', pathMatch: 'full', redirectTo: 'tenants' },
  // Each tenant's administration at /{slug}.
  { path: ':slug/login', component: Login },
  { path: ':slug/staff', component: Staff, canActivate: [tenantGuard] },
  { path: ':slug', component: TenantHome, canActivate: [tenantGuard] },
  { path: '**', redirectTo: 'tenants' },
];
