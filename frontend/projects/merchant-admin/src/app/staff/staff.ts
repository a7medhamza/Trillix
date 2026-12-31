import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import { errorMessage } from '../auth';
import { initials } from '../initials';

interface StaffMember {
  id: string;
  fullName: string;
  email: string;
  role: string;
  isActive: boolean;
  /** Has not chosen a password from the emailed link yet. */
  invited: boolean;
  createdAt: string;
}

/** What adding someone, or sending their link again, answers. */
interface StaffInvite {
  staff: StaffMember;
  emailSent: boolean;
}

// The server takes the tenant from the token.
const API = '/api/tenant/staff';

type Status = 'active' | 'invited' | 'inactive';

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
  /** What happened to the activation email. */
  protected readonly notice = signal('');

  protected readonly search = signal('');
  protected readonly statusFilter = signal<'all' | Status>('all');
  protected readonly visible = computed(() => {
    const q = this.search().trim().toLowerCase();
    const status = this.statusFilter();
    return this.staff().filter(
      (s) =>
        (status === 'all' || this.status(s) === status) &&
        (!q || s.fullName.toLowerCase().includes(q) || s.email.includes(q)),
    );
  });

  /** The drawer is open when adding (editingId null) or editing. */
  protected readonly drawerOpen = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly editing = computed(() => this.staff().find((s) => s.id === this.editingId()));
  /** The address typed in the drawer is not the saved one, where a link would go. */
  protected readonly emailChanged = computed(() => this.email().trim().toLowerCase() !== this.editing()?.email);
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
  }

  protected status(s: StaffMember): Status {
    return !s.isActive ? 'inactive' : s.invited ? 'invited' : 'active';
  }

  close(): void {
    this.drawerOpen.set(false);
    this.editingId.set(null);
    this.error.set('');
  }

  save(): void {
    const before = this.editing();
    const person = { fullName: this.fullName(), email: this.email() };
    const request: Observable<StaffInvite | null> = before
      ? this.http.put<null>(`${API}/${before.id}`, { ...person, password: this.password(), isActive: this.isActive() })
      : this.http.post<StaffInvite>(API, person);
    const linkCancelled = before?.invited && !this.password() && this.emailChanged();

    this.busy.set(true);
    this.error.set('');
    request.subscribe({
      next: (added) => {
        this.busy.set(false);
        this.close();
        if (added)
          this.notice.set(
            added.emailSent
              ? `Added. An activation link was sent to ${added.staff.email}.`
              : 'Added, but the email could not be sent. Use Resend link.',
          );
        else if (linkCancelled) this.notice.set('Email changed. The old link no longer works. Use Resend link.');
        this.load();
      },
      error: (err) => {
        this.busy.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }

  resend(): void {
    this.busy.set(true);
    this.error.set('');
    this.http.post<StaffInvite>(`${API}/${this.editingId()}/invite`, null).subscribe({
      next: ({ staff, emailSent }) => {
        this.busy.set(false);
        this.close();
        this.notice.set(emailSent ? `A new link was sent to ${staff.email}.` : 'The email could not be sent. Try Resend link again later.');
      },
      error: (err) => {
        this.busy.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }

  remove(): void {
    const id = this.editingId();
    if (!id || !confirm(`Delete ${this.editing()?.fullName}? They will no longer be able to sign in.`)) return;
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
    this.notice.set('');
    this.drawerOpen.set(true);
  }
}
