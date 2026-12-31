import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { errorMessage } from '../auth';
import { ThemeToggle } from '../theme-toggle/theme-toggle';

/** /{slug}/activate/{token}: where the emailed link leads a new staff member, to choose their password. */
@Component({
  selector: 'app-activate',
  imports: [FormsModule, ThemeToggle],
  templateUrl: './activate.html',
  styleUrl: '../login/login.scss',
})
export class Activate {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly params = inject(ActivatedRoute).snapshot.paramMap;

  protected readonly slug = this.params.get('slug')!;
  protected readonly password = signal('');
  protected readonly repeat = signal('');
  protected readonly error = signal('');
  protected readonly busy = signal(false);

  submit(): void {
    if (this.password() !== this.repeat()) {
      this.error.set("The passwords don't match.");
      return;
    }
    this.error.set('');
    this.busy.set(true);
    this.http.post('/api/admin/auth/activate', { token: this.params.get('token'), password: this.password() }).subscribe({
      next: () => this.router.navigate(['/', this.slug, 'login']),
      error: (err) => {
        this.busy.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }
}
