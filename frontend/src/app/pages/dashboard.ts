import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth';
import { Dashboard, Deal, PipelineStage } from '../core/models';
import { ThemeService } from '../core/theme';

/** Dashboard with four layouts: teal = greeting banner, indigo = icon KPIs + segmented pipeline,
 *  rose = hero with highlight figures, dark = accent-border KPIs + column chart. */
@Component({
  selector: 'app-dashboard',
  imports: [CurrencyPipe, DatePipe, RouterLink],
  template: `
    @if (data(); as d) {

      @switch (theme.current()) {
        @case ('indigo') {
          <div class="flex flex-wrap items-end justify-between gap-3">
            <div><h1 class="text-2xl font-semibold">Dashboard</h1><p class="text-sm text-slate-500">{{ greeting() }}, {{ firstName() }}. Here is your overview.</p></div>
            <a routerLink="/leads" class="btn-primary">+ New lead</a>
          </div>
          <div class="grid gap-4 sm:grid-cols-2 xl:grid-cols-4 mt-5">
            @for (k of kpis(); track k.label) {
              <div class="card p-5 flex items-center gap-4">
                <div class="h-11 w-11 rounded-xl bg-primary-50 text-primary flex items-center justify-center text-lg font-semibold">{{ k.icon }}</div>
                <div><p class="text-xs text-slate-500">{{ k.label }}</p><p class="text-2xl font-semibold">{{ k.text }}</p>@if (k.note) { <p class="text-xs text-slate-500 mt-0.5">{{ k.note }}</p> }</div>
              </div>
            }
          </div>
        }
        @case ('rose') {
          <section class="rounded-[2rem] bg-primary text-white p-7 grid gap-6 md:grid-cols-3 items-center">
            <div class="md:col-span-1">
              <p class="text-primary-100 text-sm">{{ greeting() }}</p>
              <h1 class="text-3xl font-semibold">{{ firstName() }}</h1>
              <a routerLink="/leads" class="btn bg-white text-primary hover:bg-primary-50 mt-4">+ New lead</a>
            </div>
            <div class="rounded-2xl bg-white/15 p-4"><p class="text-xs text-primary-100">Paid revenue</p><p class="text-3xl font-semibold">{{ d.paidRevenue | currency }}</p></div>
            <div class="rounded-2xl bg-white/15 p-4"><p class="text-xs text-primary-100">Active deals value</p><p class="text-3xl font-semibold">{{ d.activeDealsValue | currency }}</p></div>
          </section>
          <div class="grid gap-4 grid-cols-2 mt-5">
            <div class="card p-5 rounded-3xl"><p class="label">Total leads</p><p class="text-3xl font-semibold">{{ d.totalLeads }}</p></div>
            <div class="card p-5 rounded-3xl"><p class="label">Unpaid invoices</p><p class="text-3xl font-semibold text-primary">{{ d.unpaidInvoices }}</p></div>
          </div>
        }
        @case ('dark') {
          <div class="flex flex-wrap items-end justify-between gap-3">
            <div><h1 class="text-2xl font-semibold">Overview</h1><p class="text-sm text-slate-500">{{ greeting() }}, {{ firstName() }}</p></div>
            <a routerLink="/leads" class="btn-primary">+ New lead</a>
          </div>
          <div class="grid gap-4 sm:grid-cols-2 xl:grid-cols-4 mt-5">
            @for (k of kpis(); track k.label) {
              <div class="card p-5 border-l-4 border-l-primary"><p class="text-xs uppercase tracking-wide text-slate-500">{{ k.label }}</p><p class="text-2xl font-semibold mt-1">{{ k.text }}</p>@if (k.note) { <p class="text-xs text-slate-500 mt-0.5">{{ k.note }}</p> }</div>
            }
          </div>
        }
        @default {
          <section class="rounded-2xl bg-primary text-white px-6 py-5 flex flex-wrap items-center justify-between gap-4">
            <div>
              <h1 class="text-xl font-semibold">{{ greeting() }}, {{ firstName() }}</h1>
              <p class="text-sm text-primary-100 mt-1">
                You have {{ d.overdueLeads.length }} overdue {{ d.overdueLeads.length === 1 ? 'lead' : 'leads' }}
                and {{ d.unpaidInvoices }} unpaid {{ d.unpaidInvoices === 1 ? 'invoice' : 'invoices' }}.
              </p>
            </div>
            <a routerLink="/leads" class="btn bg-white text-primary hover:bg-primary-50">+ New lead</a>
          </section>
          <div class="grid gap-4 sm:grid-cols-2 xl:grid-cols-4 mt-5">
            @for (k of kpis(); track k.label) {
              <div class="card p-5"><p class="label">{{ k.label }}</p><p class="text-3xl font-semibold">{{ k.text }}</p>@if (k.note) { <p class="text-xs text-slate-500 mt-0.5">{{ k.note }}</p> }</div>
            }
          </div>
        }
      }

      <div class="grid gap-5 lg:grid-cols-5 mt-5">
        <section class="card p-5 lg:col-span-3">
          <h2 class="font-semibold mb-4">Pipeline by stage</h2>
          @switch (theme.current()) {
            @case ('indigo') {
              <div class="flex h-4 rounded-full overflow-hidden bg-slate-100">
                @for (s of stageRows(); track s.id) { <div [style.width.%]="s.share" [style.background]="s.color" [title]="s.name + ': ' + s.count"></div> }
              </div>
              <ul class="mt-4 grid grid-cols-2 sm:grid-cols-5 gap-3 text-sm">
                @for (s of stageRows(); track s.id) {
                  <li><span class="inline-block h-2.5 w-2.5 rounded-full mr-1.5" [style.background]="s.color"></span><span class="text-slate-500">{{ s.name }}</span><p class="text-xl font-semibold">{{ s.count }}</p></li>
                }
              </ul>
            }
            @case ('dark') {
              <div class="flex items-end gap-4 h-44">
                @for (s of stageRows(); track s.id) {
                  <div class="flex-1 flex flex-col items-center justify-end h-full gap-2">
                    <span class="text-sm font-medium">{{ s.count }}</span>
                    <div class="w-full rounded-t-lg min-h-1" [style.height.%]="s.pct * 0.8" [style.background]="s.color"></div>
                    <span class="text-xs text-slate-500">{{ s.name }}</span>
                  </div>
                }
              </div>
            }
            @default {
              <div class="space-y-3">
                @for (s of stageRows(); track s.id) {
                  <div class="grid grid-cols-[6.5rem_1fr_2rem] items-center gap-3 text-sm">
                    <span class="text-slate-500">{{ s.name }}</span>
                    <div class="h-3 rounded-full bg-slate-100"><div class="h-3 rounded-full" [style.width.%]="s.pct" [style.background]="s.color"></div></div>
                    <span class="text-right font-medium">{{ s.count }}</span>
                  </div>
                }
              </div>
            }
          }
        </section>

        <section class="card lg:col-span-2">
          <div class="px-5 py-4 border-b border-slate-200 flex items-center justify-between">
            <h2 class="font-semibold">Overdue leads (&gt;24h)</h2>
            <span class="badge bg-red-100 text-red-700">{{ d.overdueLeads.length }}</span>
          </div>
          @if (d.overdueLeads.length) {
            <ul class="divide-y divide-slate-100">
              @for (c of d.overdueLeads; track c.id) {
                <li class="px-5 py-3 flex items-center justify-between gap-3">
                  <div class="min-w-0">
                    <p class="text-sm font-medium truncate">{{ c.fullName }} <span class="text-slate-400">· {{ c.companyName }}</span></p>
                    <p class="text-xs text-slate-500">Added {{ c.createdAt | date: 'medium' }} · {{ c.assignedToName }}</p>
                  </div>
                  <a routerLink="/leads" class="text-sm font-medium text-primary hover:underline shrink-0">Follow up</a>
                </li>
              }
            </ul>
          } @else { <p class="px-5 py-6 text-sm text-slate-500">No overdue leads. Nice work.</p> }
        </section>
      </div>

      <section class="card mt-5 overflow-x-auto">
        <div class="px-5 py-4 border-b border-slate-200"><h2 class="font-semibold">Recent deals</h2></div>
        <table class="min-w-full">
          <thead><tr><th class="th">Deal</th><th class="th">Contact</th><th class="th">Stage</th><th class="th text-right">Value</th></tr></thead>
          <tbody class="divide-y divide-slate-100">
            @for (x of d.recentDeals; track x.id) {
              <tr>
                <td class="td font-medium">{{ x.title }}</td><td class="td">{{ x.contactName }}</td>
                <td class="td">
                  <span class="badge" [class]="x.stage === 'Won' ? 'bg-emerald-100 text-emerald-700' : x.stage === 'Lost' ? 'bg-red-100 text-red-700' : 'bg-primary-50 text-primary'">{{ x.stage }}</span>
                </td>
                <td class="td text-right">{{ x.value | currency }}</td>
              </tr>
            }
          </tbody>
        </table>
      </section>
    } @else { <p class="text-slate-500">Loading…</p> }
  `,
})
export class DashboardPage implements OnInit {
  private api = inject(ApiService);
  private auth = inject(AuthService);
  private cur = new CurrencyPipe('en-US');
  theme = inject(ThemeService);
  data = signal<Dashboard | null>(null);
  deals = signal<Deal[]>([]);
  stages = signal<PipelineStage[]>([]);

  private colors: Record<string, string> = {
    New: 'color-mix(in srgb, var(--color-primary) 40%, white)', Contacted: 'color-mix(in srgb, var(--color-primary) 70%, white)',
    'Proposal Sent': 'var(--color-primary)', Won: 'var(--color-success)', Lost: 'var(--color-danger)',
  };

  /** Custom stages get a tint of the primary colour. */
  private colorFor(name: string, i: number) {
    return this.colors[name] ?? `color-mix(in srgb, var(--color-primary) ${25 + ((i * 17) % 55)}%, white)`;
  }

  firstName = computed(() => (this.auth.user()?.fullName ?? '').split(' ')[0]);
  greeting() {
    const h = new Date().getHours();
    return h < 12 ? 'Good morning' : h < 18 ? 'Good afternoon' : 'Good evening';
  }

  kpis = computed(() => {
    const d = this.data();
    if (!d) return [];
    return [
      { label: 'Total leads', text: String(d.totalLeads), icon: '◉', note: '' },
      { label: 'Active deals value', text: this.cur.transform(d.activeDealsValue, d.baseCurrency) ?? '', icon: '◆', note: '' },
      { label: 'Paid revenue', text: this.cur.transform(d.paidRevenue, d.baseCurrency) ?? '', icon: '$', note: `Payments received, converted to ${d.baseCurrency}` },
      { label: 'Pending invoices', text: this.cur.transform(d.pendingBalance, d.baseCurrency) ?? '', icon: '!', note: `${d.unpaidInvoices} open · balance in ${d.baseCurrency}` },
    ];
  });

  stageRows = computed(() => {
    const all = this.deals();
    const counts = this.stages().map((s, i) => ({ id: s.id, name: s.name, color: this.colorFor(s.name, i), count: all.filter(d => d.stageId === s.id).length }));
    const max = Math.max(1, ...counts.map(c => c.count));
    const total = Math.max(1, counts.reduce((n, c) => n + c.count, 0));
    return counts.map(c => ({ ...c, pct: (c.count / max) * 100, share: (c.count / total) * 100 }));
  });

  ngOnInit() {
    this.api.dashboard().subscribe(d => this.data.set(d));
    this.api.deals().subscribe(d => this.deals.set(d));
    this.api.pipelineStages().subscribe(s => this.stages.set(s));
  }
}
