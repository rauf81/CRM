import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth';
import { ThemeService } from '../core/theme';
import { Logo } from './logo';
import { ThemePicker } from './theme-picker';

/** Midnight dark uses a left sidebar; the three light themes use a top navigation bar. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Logo, ThemePicker],
  template: `
    @if (theme.current() === 'dark') {
      <div class="min-h-screen flex">
        <aside class="no-print w-60 shrink-0 bg-slate-900 border-r border-slate-200 flex flex-col p-3">
          <a routerLink="/dashboard" class="flex items-center gap-2.5 px-2 py-3">
            <app-logo [size]="32" /><span class="font-semibold text-lg text-slate-700">Orbita</span>
          </a>
          <nav class="mt-3 flex-1 space-y-1">
            @for (item of nav(); track item.path) {
              <a [routerLink]="item.path" routerLinkActive="bg-primary text-white"
                 class="block rounded-lg px-3 py-2 text-sm text-slate-600 hover:bg-slate-100">{{ item.label }}</a>
            }
          </nav>
          <div class="border-t border-slate-200 pt-3 space-y-3">
            <app-theme-picker />
            <div class="flex items-center gap-2">
              <div class="h-8 w-8 rounded-full bg-primary-50 text-primary text-xs font-semibold flex items-center justify-center">{{ initials() }}</div>
              <div class="leading-tight min-w-0">
                <p class="text-sm font-medium text-slate-700 truncate">{{ auth.user()?.fullName }}</p>
                <p class="text-xs text-slate-500">{{ roleLabel() }}</p>
              </div>
            </div>
            <button class="btn-secondary w-full" (click)="auth.logout()">Log out</button>
          </div>
        </aside>
        <main class="flex-1 min-w-0 p-6"><router-outlet /></main>
      </div>
    } @else {
      <div class="min-h-screen flex flex-col">
        <header class="no-print bg-white border-b border-slate-200 h-16 px-6 flex items-center gap-6">
          <a routerLink="/dashboard" class="flex items-center gap-2.5">
            <app-logo [size]="32" />
            <span class="font-semibold text-slate-700 text-lg">Orbita</span>
          </a>
          <nav class="flex-1 flex items-center gap-1 overflow-x-auto">
            @for (item of nav(); track item.path) {
              <a [routerLink]="item.path" routerLinkActive="bg-primary-50 text-primary font-medium"
                 class="px-4 py-1.5 text-sm text-slate-600 hover:bg-slate-100 whitespace-nowrap"
                 [class]="theme.current() === 'indigo' ? 'rounded-lg' : 'rounded-full'">{{ item.label }}</a>
            }
          </nav>
          <div class="flex items-center gap-3">
            <app-theme-picker />
            <div class="h-8 w-8 rounded-full bg-primary-50 text-primary text-xs font-semibold flex items-center justify-center">{{ initials() }}</div>
            <div class="hidden sm:block leading-tight">
              <p class="text-sm font-medium text-slate-700">{{ auth.user()?.fullName }}</p>
              <p class="text-xs text-slate-500">{{ roleLabel() }}</p>
            </div>
            <button class="btn-secondary" (click)="auth.logout()">Log out</button>
          </div>
        </header>
        <main class="flex-1 p-6 max-w-7xl w-full mx-auto"><router-outlet /></main>
      </div>
    }
  `,
})
export class Shell {
  auth = inject(AuthService);
  theme = inject(ThemeService);

  initials = computed(() =>
    (this.auth.user()?.fullName ?? '').split(/\s+/).filter(Boolean).slice(0, 2).map(s => s[0].toUpperCase()).join(''));
  roleLabel = computed(() => this.auth.user()?.role === 'SalesRep' ? 'Sales Rep' : 'Admin');

  nav() {
    const items = [
      { path: '/dashboard', label: 'Dashboard' },
      { path: '/leads', label: 'Leads' },
      { path: '/deals', label: 'Deals' },
      { path: '/invoices', label: 'Invoices' },
    ];
    if (this.auth.isAdmin()) items.push({ path: '/team', label: 'Team & Settings' });
    if (this.auth.isAdmin()) items.push({ path: '/settings/pipeline', label: 'Pipeline' });
    if (this.auth.isAdmin()) items.push({ path: '/settings/automation', label: 'Automation' });
    if (this.auth.isAdmin()) items.push({ path: '/settings/audit-logs', label: 'Audit Logs' });
    return items;
  }
}
