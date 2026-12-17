import { Injectable, signal } from '@angular/core';

export type ThemeId = 'teal' | 'indigo' | 'rose' | 'dark';

export const THEMES: { id: ThemeId; label: string; swatch: string }[] = [
  { id: 'teal', label: 'Teal light', swatch: '#0F766E' },
  { id: 'indigo', label: 'Indigo light', swatch: '#4F46E5' },
  { id: 'rose', label: 'Rose sunset', swatch: '#E11D48' },
  { id: 'dark', label: 'Midnight dark', swatch: '#0F172A' },
];

const KEY = 'crm_theme';

/** Run-time theme selection: sets data-theme on <html>; remembered in this browser only. */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  readonly current = signal<ThemeId>(this.load());

  constructor() { this.apply(this.current()); }

  set(id: ThemeId) {
    this.current.set(id);
    this.apply(id);
    try { localStorage.setItem(KEY, id); } catch { /* storage unavailable: selection still applies for this session */ }
  }

  private apply(id: ThemeId) { document.documentElement.setAttribute('data-theme', id); }

  private load(): ThemeId {
    try {
      const v = localStorage.getItem(KEY) as ThemeId | null;
      if (v && THEMES.some(t => t.id === v)) return v;
    } catch { /* ignore */ }
    return 'teal';
  }
}
