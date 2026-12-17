import { Component, signal } from '@angular/core';
import { Icon } from '../icon/icon';

/** localStorage key; index.html reads it too, so a saved theme applies before the app starts. */
export const THEME_KEY = 'trillix.theme';

/** Switches between light and dark by setting <html data-theme>, which styles/theme.scss reads. */
@Component({
  selector: 'app-theme-toggle',
  imports: [Icon],
  templateUrl: './theme-toggle.html',
  styleUrl: './theme-toggle.scss',
})
export class ThemeToggle {
  protected readonly dark = signal(isDark());

  toggle(): void {
    const next = this.dark() ? 'light' : 'dark';
    document.documentElement.dataset['theme'] = next;
    localStorage.setItem(THEME_KEY, next);
    this.dark.set(next === 'dark');
  }
}

/** The chosen theme, or the operating system's when the user has not chosen one. */
function isDark(): boolean {
  const chosen = document.documentElement.dataset['theme'];
  return chosen ? chosen === 'dark' : (window.matchMedia?.('(prefers-color-scheme: dark)').matches ?? false);
}
