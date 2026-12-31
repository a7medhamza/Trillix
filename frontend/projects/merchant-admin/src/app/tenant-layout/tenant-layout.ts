import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, Injectable, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../auth';
import { initials } from '../initials';
import { Icon } from '../icon/icon';
import { SidebarState } from '../sidebar-state';
import { ThemeToggle } from '../theme-toggle/theme-toggle';

export interface Tenant {
  id: string;
  name: string;
  slug: string;
  isActive: boolean;
  logo?: string | null;
}

/** The tenant of the current /{slug} pages, loaded once by the layout and read by its pages. */
@Injectable()
export class CurrentTenant {
  readonly tenant = signal<Tenant | null>(null);
}

/** Sidebar and account area around every page of a tenant's administration. */
@Component({
  selector: 'app-tenant-layout',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ThemeToggle, Icon],
  providers: [CurrentTenant],
  templateUrl: './tenant-layout.html',
  styleUrl: './tenant-layout.scss',
})
export class TenantLayout implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly sidebar = inject(SidebarState);
  protected readonly slug = inject(ActivatedRoute).snapshot.paramMap.get('slug')!;
  protected readonly tenant = inject(CurrentTenant).tenant;
  protected readonly user = this.auth.claims();
  protected readonly userInitials = initials(this.user.name);
  protected readonly impersonating = this.auth.isImpersonating();
  protected readonly logo = computed(() => initials(this.tenant()?.name ?? this.slug)[0]);

  ngOnInit(): void {
    // A failure here is shown by the page itself (it calls the API too); the sidebar falls back to the slug.
    this.http.get<Tenant>('/api/tenant').subscribe({ next: (t) => this.tenant.set(t), error: () => {} });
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
