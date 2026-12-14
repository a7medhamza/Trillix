import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { errorMessage } from '../auth';
import { initials } from '../initials';

interface StaffMember {
  id: string;
  fullName: string;
  email: string;
  role: string;
  isActive: boolean;
  createdAt: string;
}

// The server takes the tenant from the token.
const API = '/api/tenant/staff';

/** The staff of one tenant, at /{slug}/staff: a list, and a drawer to add or edit. */
@Component({
  selector: 'app-staff',
  imports: [FormsModule, DatePipe],
  templateUrl: './staff.html',
  styleUrl: './staff.scss',
  host: { class: 'content' },
})
export class Staff implements OnInit {
  private readonly http = inject(HttpClient);
  protected readonly initials = initials;

  protected readonly staff = signal<StaffMember[]>([]);
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected readonly search = signal('');
  protected readonly statusFilter = signal<'all' | 'active' | 'inactive'>('all');
  protected readonly visible = computed(() => {
    const q = this.search().trim().toLowerCase();
    const status = this.statusFilter();
    return this.staff().filter(
      (s) =>
        (status === 'all' || s.isActive === (status === 'active')) &&
        (!q || s.fullName.toLowerCase().includes(q) || s.email.includes(q)),
    );
  });

  /** The drawer is open when adding (editingId null) or editing. */
  protected readonly drawerOpen = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly editingName = signal('');
  protected readonly fullName = signal('');
  protected readonly email = signal('');
  protected readonly password = signal('');
  protected readonly isActive = signal(true);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.http.get<StaffMember[]>(API).subscribe({
      next: (list) => {
        this.staff.set(list);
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

  edit(s: StaffMember): void {
    this.open(s.id, s.fullName, s.email, s.isActive);
    this.editingName.set(s.fullName);
  }

  close(): void {
    this.drawerOpen.set(false);
    this.editingId.set(null);
    this.error.set('');
  }

  save(): void {
    const id = this.editingId();
    const body = { fullName: this.fullName(), email: this.email(), password: this.password(), isActive: this.isActive() };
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

  remove(): void {
    const id = this.editingId();
    if (!id || !confirm(`Delete ${this.editingName()}? They will no longer be able to sign in.`)) return;
    this.http.delete(`${API}/${id}`).subscribe({
      next: () => {
        this.close();
        this.load();
      },
      error: (err) => this.error.set(errorMessage(err)),
    });
  }

  private open(id: string | null, fullName: string, email: string, isActive: boolean): void {
    this.editingId.set(id);
    this.fullName.set(fullName);
    this.email.set(email);
    this.password.set('');
    this.isActive.set(isActive);
    this.error.set('');
    this.drawerOpen.set(true);
  }
}
