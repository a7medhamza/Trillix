import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService, errorMessage } from '../auth';

interface Tenant {
  id: string;
  name: string;
  slug: string;
  isActive: boolean;
  createdAt: string;
  updatedAt: string | null;
}

const API = '/api/platform/tenants';

@Component({
  selector: 'app-tenants',
  imports: [FormsModule, DatePipe],
  template: `
    <header class="bar">
      <h1>Tenants</h1>
      <button class="link" (click)="logout()">Sign out</button>
    </header>

    <main class="card">
      <h2>{{ editingId() ? 'Edit tenant' : 'Add tenant' }}</h2>
      <form class="row" (ngSubmit)="save()">
        <label>Name <input name="name" [(ngModel)]="name" required maxlength="200" /></label>
        <label>Slug (subdomain) <input name="slug" [(ngModel)]="slug" required maxlength="63" placeholder="my-shop" /></label>
        <label class="check"><input type="checkbox" name="isActive" [(ngModel)]="isActive" /> Active</label>
        <button type="submit" [disabled]="busy()">{{ editingId() ? 'Save' : 'Add' }}</button>
        @if (editingId()) { <button type="button" class="link" (click)="resetForm()">Cancel</button> }
      </form>
      @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    </main>

    <main class="card">
      @if (loading()) {
        <p class="muted">Loading…</p>
      } @else if (tenants().length === 0) {
        <p class="muted">No tenants yet.</p>
      } @else {
        <table>
          <thead>
            <tr><th>Name</th><th>Slug</th><th>Status</th><th>Created</th><th></th></tr>
          </thead>
          <tbody>
            @for (t of tenants(); track t.id) {
              <tr>
                <td>{{ t.name }}</td>
                <td><code>{{ t.slug }}</code></td>
                <td>
                  <span class="badge" [class.off]="!t.isActive">{{ t.isActive ? 'Active' : 'Inactive' }}</span>
                </td>
                <td>{{ t.createdAt | date: 'medium' }}</td>
                <td class="actions">
                  <button class="link" (click)="edit(t)">Edit</button>
                  <button class="link danger" (click)="remove(t)">Delete</button>
                </td>
              </tr>
            }
          </tbody>
        </table>
      }
    </main>
  `,
})
export class Tenants implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly tenants = signal<Tenant[]>([]);
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected readonly editingId = signal<string | null>(null);
  protected readonly name = signal('');
  protected readonly slug = signal('');
  protected readonly isActive = signal(true);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.http.get<Tenant[]>(API).subscribe({
      next: (list) => {
        this.tenants.set(list);
        this.loading.set(false);
      },
      error: (err) => {
        this.loading.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }

  edit(t: Tenant): void {
    this.editingId.set(t.id);
    this.name.set(t.name);
    this.slug.set(t.slug);
    this.isActive.set(t.isActive);
    this.error.set('');
  }

  resetForm(): void {
    this.editingId.set(null);
    this.name.set('');
    this.slug.set('');
    this.isActive.set(true);
  }

  save(): void {
    const id = this.editingId();
    const body = { name: this.name(), slug: this.slug(), isActive: this.isActive() };
    const request = id ? this.http.put(`${API}/${id}`, body) : this.http.post(API, body);

    this.busy.set(true);
    this.error.set('');
    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.resetForm();
        this.load();
      },
      error: (err) => {
        this.busy.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }

  remove(t: Tenant): void {
    if (!confirm(`Delete tenant "${t.name}"? Its slug cannot be reused afterwards.`)) return;
    this.http.delete(`${API}/${t.id}`).subscribe({
      next: () => {
        if (this.editingId() === t.id) this.resetForm();
        this.load();
      },
      error: (err) => this.error.set(errorMessage(err)),
    });
  }

  logout(): void {
    this.auth.logout();
    this.router.navigate(['/login']);
  }
}
