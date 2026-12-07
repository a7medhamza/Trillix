import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService, errorMessage } from '../auth';

@Component({
  selector: 'app-login',
  imports: [FormsModule],
  template: `
    <main class="card narrow">
      <h1>Trillix platform</h1>
      <p class="muted">Sign in as SuperAdmin</p>

      <form (ngSubmit)="submit()">
        <label>Email
          <input type="email" name="email" [(ngModel)]="email" required autocomplete="username" />
        </label>
        <label>Password
          <input type="password" name="password" [(ngModel)]="password" required autocomplete="current-password" />
        </label>

        @if (error()) { <p class="error" role="alert">{{ error() }}</p> }

        <button type="submit" [disabled]="busy()">{{ busy() ? 'Signing in…' : 'Sign in' }}</button>
      </form>
    </main>
  `,
})
export class Login {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly email = signal('');
  protected readonly password = signal('');
  protected readonly error = signal('');
  protected readonly busy = signal(false);

  submit(): void {
    this.error.set('');
    this.busy.set(true);
    this.http
      .post<{ accessToken: string }>('/api/admin/auth/login', { email: this.email(), password: this.password() })
      .subscribe({
        next: ({ accessToken }) => {
          this.busy.set(false);
          if (this.auth.claims(accessToken).role !== 'SuperAdmin') {
            this.error.set('This account is not a SuperAdmin.');
            return;
          }
          this.auth.save(accessToken);
          this.router.navigate(['/tenants']);
        },
        error: (err) => {
          this.busy.set(false);
          this.error.set(err.status === 401 ? 'Wrong email or password.' : errorMessage(err));
        },
      });
  }
}
