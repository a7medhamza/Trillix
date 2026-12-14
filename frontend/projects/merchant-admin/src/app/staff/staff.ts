import { HttpClient } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { errorMessage } from '../auth';

interface StaffMember {
  id: string;
  fullName: string;
  email: string;
  role: string;
  isActive: boolean;
  createdAt: string;
}

// The server takes the tenant from the token, so the slug is only for links.
const API = '/api/tenant/staff';

/** The staff of one tenant, at /{slug}/staff. */
@Component({
  selector: 'app-staff',
  imports: [FormsModule, RouterLink],
  templateUrl: './staff.html',
  // Same table, badge and bar look as the platform's tenant table.
  styleUrls: ['../tenants/tenants.scss', './staff.scss'],
})
export class Staff implements OnInit {
  private readonly http = inject(HttpClient);

  protected readonly slug = inject(ActivatedRoute).snapshot.paramMap.get('slug')!;
  protected readonly staff = signal<StaffMember[]>([]);
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected readonly editingId = signal<string | null>(null);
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

  edit(s: StaffMember): void {
    this.editingId.set(s.id);
    this.fullName.set(s.fullName);
    this.email.set(s.email);
    this.password.set('');
    this.isActive.set(s.isActive);
    this.error.set('');
  }

  resetForm(): void {
    this.editingId.set(null);
    this.fullName.set('');
    this.email.set('');
    this.password.set('');
    this.isActive.set(true);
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
        this.resetForm();
        this.load();
      },
      error: (err) => {
        this.busy.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }

  remove(s: StaffMember): void {
    if (!confirm(`Delete ${s.fullName}? They will no longer be able to sign in.`)) return;
    this.http.delete(`${API}/${s.id}`).subscribe({
      next: () => {
        if (this.editingId() === s.id) this.resetForm();
        this.load();
      },
      error: (err) => this.error.set(errorMessage(err)),
    });
  }
}
