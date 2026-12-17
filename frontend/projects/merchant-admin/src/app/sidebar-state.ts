import { Injectable, signal } from '@angular/core';

const KEY = 'trillix.sidebar';

/** Whether the sidebar is open (icons and titles) or collapsed (icons only). Remembered on this device. */
@Injectable({ providedIn: 'root' })
export class SidebarState {
  readonly open = signal(localStorage.getItem(KEY) !== 'closed');

  toggle(): void {
    this.open.update((open) => !open);
    localStorage.setItem(KEY, this.open() ? 'open' : 'closed');
  }
}
