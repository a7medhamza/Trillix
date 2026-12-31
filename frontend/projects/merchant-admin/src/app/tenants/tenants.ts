import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { AuthService, errorMessage } from '../auth';
import { initials } from '../initials';
import { Icon } from '../icon/icon';
import { SidebarState } from '../sidebar-state';
import { ThemeToggle } from '../theme-toggle/theme-toggle';

interface Tenant {
  id: string;
  name: string;
  slug: string;
  isActive: boolean;
  logo: string | null;
  createdAt: string;
  updatedAt: string | null;
}

const API = '/api/platform/tenants';

/** The SuperAdmin's platform console at /tenants. */
@Component({
  selector: 'app-tenants',
  imports: [FormsModule, DatePipe, ThemeToggle, Icon, RouterLink],
  templateUrl: './tenants.html',
  styleUrl: './tenants.scss',
})
export class Tenants implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly sidebar = inject(SidebarState);

  protected readonly userName = this.auth.claims().name ?? '';
  protected readonly userInitials = initials(this.userName);
  /** Where a tenant's administration lives: this site, then /{slug}. */
  protected readonly origin = location.host;

  protected readonly tenants = signal<Tenant[]>([]);
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected readonly search = signal('');
  protected readonly statusFilter = signal<'all' | 'active' | 'inactive'>('all');
  protected readonly visible = computed(() => {
    const q = this.search().trim().toLowerCase();
    const status = this.statusFilter();
    return this.tenants().filter(
      (t) => (status === 'all' || t.isActive === (status === 'active')) && (!q || t.name.toLowerCase().includes(q) || t.slug.includes(q)),
    );
  });
  protected readonly activeCount = computed(() => this.tenants().filter((t) => t.isActive).length);

  /** The drawer is open when adding (editingId null) or editing. */
  protected readonly drawerOpen = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly editingName = signal('');
  protected readonly logo = computed(() => this.tenants().find((t) => t.id === this.editingId())?.logo);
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

  add(): void {
    this.open(null, '', '', true);
  }

  edit(t: Tenant): void {
    this.open(t.id, t.name, t.slug, t.isActive);
    this.editingName.set(t.name);
  }

  close(): void {
    this.drawerOpen.set(false);
    this.editingId.set(null);
    this.error.set('');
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
        this.close();
        this.load();
      },
      error: (err) => {
        this.busy.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }

  /** A logo is saved at once, apart from the form's other fields. */
  pickLogo(input: HTMLInputElement): void {
    const file = input.files?.[0];
    if (!file) return;
    const form = new FormData();
    form.append('image', file);
    this.changeLogo(this.http.put(`${API}/${this.editingId()}/logo`, form));
    input.value = ''; // so that picking the same file again counts as a change
  }

  removeLogo(): void {
    this.changeLogo(this.http.delete(`${API}/${this.editingId()}/logo`));
  }

  private changeLogo(request: Observable<unknown>): void {
    this.busy.set(true);
    this.error.set('');
    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.load();
      },
      error: (err) => {
        this.busy.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }

  remove(): void {
    const id = this.editingId();
    if (!id || !confirm(`Delete tenant "${this.editingName()}"? Its address cannot be reused afterwards.`)) return;
    this.http.delete(`${API}/${id}`).subscribe({
      next: () => {
        this.close();
        this.load();
      },
      error: (err) => this.error.set(errorMessage(err)),
    });
  }

  /** Impersonation: opens the tenant's administration as this SuperAdmin. */
  enter(t: Tenant): void {
    this.error.set('');
    this.http.post<{ accessToken: string }>(`${API}/${t.id}/enter`, {}).subscribe({
      next: ({ accessToken }) => {
        this.auth.enterTenant(accessToken);
        this.router.navigate(['/', t.slug]);
      },
      error: (err) => this.error.set(errorMessage(err)),
    });
  }

  logout(): void {
    this.auth.logout();
    this.router.navigate(['/login']);
  }

  private open(id: string | null, name: string, slug: string, isActive: boolean): void {
    this.editingId.set(id);
    this.name.set(name);
    this.slug.set(slug);
    this.isActive.set(isActive);
    this.error.set('');
    this.drawerOpen.set(true);
  }
}
