import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { AuthService, errorMessage } from '../auth';
import { ThemeToggle } from '../theme-toggle/theme-toggle';

/** The platform login (/login, SuperAdmins only) and each tenant's own login (/{slug}/login). */
@Component({
  selector: 'app-login',
  imports: [FormsModule, ThemeToggle],
  templateUrl: './login.html',
  styleUrl: './login.scss',
})
export class Login {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  /** Set on a tenant's login page. */
  protected readonly slug = inject(ActivatedRoute).snapshot.paramMap.get('slug');

  protected readonly email = signal('');
  protected readonly password = signal('');
  protected readonly error = signal('');
  protected readonly busy = signal(false);

  submit(): void {
    this.error.set('');
    this.busy.set(true);
    // The server accepts only SuperAdmins on the platform, and only the tenant's staff or SuperAdmins on a tenant page.
    this.http
      .post<{ accessToken: string }>('/api/admin/auth/login', {
        email: this.email(),
        password: this.password(),
        tenantSlug: this.slug,
      })
      .subscribe({
        next: ({ accessToken }) => {
          this.busy.set(false);
          this.auth.logout(); // drop any session from another tenant or the platform
          this.auth.save(accessToken);
          this.router.navigate(this.slug ? ['/', this.slug] : ['/tenants']);
        },
        error: (err) => {
          this.busy.set(false);
          this.error.set(err.status === 401 ? 'Wrong email or password.' : errorMessage(err));
        },
      });
  }
}
