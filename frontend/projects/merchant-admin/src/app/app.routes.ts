import { Routes } from '@angular/router';
import { superAdminGuard } from './auth';
import { Login } from './login/login';
import { Tenants } from './tenants/tenants';

export const routes: Routes = [
  { path: 'login', component: Login },
  { path: 'tenants', component: Tenants, canActivate: [superAdminGuard] },
  { path: '', pathMatch: 'full', redirectTo: 'tenants' },
  { path: '**', redirectTo: 'tenants' },
];
