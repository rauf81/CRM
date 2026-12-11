import { Component, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="flex min-h-screen">
      <aside class="no-print bg-slate-900 text-slate-200 flex flex-col transition-all duration-200"
             [class.w-60]="!collapsed()" [class.w-16]="collapsed()">
        <div class="h-16 flex items-center px-4 gap-3 border-b border-slate-800">
          <div class="h-8 w-8 rounded-lg bg-primary flex items-center justify-center font-bold text-white shrink-0">C</div>
          @if (!collapsed()) { <span class="font-semibold text-white">CRM Portal</span> }
        </div>
        <nav class="flex-1 p-2 space-y-1">
          @for (item of nav(); track item.path) {
            <a [routerLink]="item.path" routerLinkActive="bg-primary text-white" [title]="item.label"
               class="flex items-center gap-3 rounded-lg px-3 py-2 text-sm hover:bg-slate-800">
              <span class="w-5 text-center shrink-0">{{ item.icon }}</span>
              @if (!collapsed()) { <span>{{ item.label }}</span> }
            </a>
          }
        </nav>
        <button class="m-2 rounded-lg px-3 py-2 text-sm text-slate-400 hover:bg-slate-800 text-left"
                (click)="collapsed.set(!collapsed())">{{ collapsed() ? '»' : '« Collapse' }}</button>
      </aside>

      <div class="flex-1 min-w-0 flex flex-col">
        <header class="no-print h-16 bg-white border-b border-slate-200 flex items-center justify-end gap-4 px-6">
          <span class="text-sm font-medium text-slate-700">{{ auth.user()?.fullName }}</span>
          <span class="badge" [class]="auth.isAdmin() ? 'bg-indigo-100 text-indigo-700' : 'bg-slate-100 text-slate-700'">
            {{ auth.user()?.role === 'SalesRep' ? 'Sales Rep' : 'Admin' }}
          </span>
          <button class="btn-secondary" (click)="auth.logout()">Logout</button>
        </header>
        <main class="flex-1 p-6"><router-outlet /></main>
      </div>
    </div>
  `,
})
export class Shell {
  auth = inject(AuthService);
  collapsed = signal(false);

  nav() {
    const items = [
      { path: '/dashboard', label: 'Dashboard', icon: '▦' },
      { path: '/leads', label: 'Leads & Contacts', icon: '☺' },
      { path: '/deals', label: 'Deals Pipeline', icon: '◫' },
      { path: '/invoices', label: 'Invoices', icon: '▤' },
    ];
    if (this.auth.isAdmin()) items.push({ path: '/team', label: 'Team & Settings', icon: '⚙' });
    return items;
  }
}
