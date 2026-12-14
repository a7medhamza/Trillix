import { HttpClient } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService, errorMessage } from '../auth';

interface Tenant {
  id: string;
  name: string;
  slug: string;
  isActive: boolean;
}

/** A tenant's administration home at /{slug}. */
@Component({
  selector: 'app-tenant-home',
  imports: [RouterLink],
  templateUrl: './tenant-home.html',
  styleUrl: './tenant-home.scss',
})
export class TenantHome implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly slug = inject(ActivatedRoute).snapshot.paramMap.get('slug')!;
  protected readonly user = this.auth.claims();
  protected readonly impersonating = this.auth.isImpersonating();
  protected readonly tenant = signal<Tenant | null>(null);
  protected readonly error = signal('');

  ngOnInit(): void {
    this.http.get<Tenant>('/api/tenant').subscribe({
      next: (t) => this.tenant.set(t),
      error: (err) => this.error.set(errorMessage(err)),
    });
  }

  backToPlatform(): void {
    // A SuperAdmin who signed in on the tenant's own page has no platform session to return to.
    this.router.navigate(this.auth.leaveTenant() ? ['/tenants'] : ['/login']);
  }

  logout(): void {
    this.auth.logout();
    this.router.navigate(['/', this.slug, 'login']);
  }
}
