import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { Dashboard, STAGE_LABEL } from '../core/models';

@Component({
  selector: 'app-dashboard',
  imports: [CurrencyPipe, DatePipe, RouterLink],
  template: `
    <h1 class="text-2xl font-semibold mb-6">Dashboard</h1>
    @if (data(); as d) {
      <div class="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <div class="card p-5"><p class="label">Total Leads</p><p class="text-3xl font-semibold">{{ d.totalLeads }}</p></div>
        <div class="card p-5"><p class="label">Active Deals Value</p><p class="text-3xl font-semibold">{{ d.activeDealsValue | currency }}</p></div>
        <div class="card p-5"><p class="label">Paid Revenue</p><p class="text-3xl font-semibold text-success">{{ d.paidRevenue | currency }}</p></div>
        <div class="card p-5"><p class="label">Unpaid Invoices</p><p class="text-3xl font-semibold">{{ d.unpaidInvoices }}</p></div>
      </div>

      <section class="card mt-6">
        <div class="px-5 py-4 border-b border-slate-200 flex items-center justify-between">
          <h2 class="font-semibold text-danger">Overdue Leads (&gt;24h)</h2>
          <span class="badge bg-red-100 text-danger">{{ d.overdueLeads.length }}</span>
        </div>
        @if (d.overdueLeads.length) {
          <ul class="divide-y divide-slate-100">
            @for (c of d.overdueLeads; track c.id) {
              <li class="px-5 py-3 flex items-center justify-between">
                <div>
                  <p class="text-sm font-medium">{{ c.fullName }} <span class="text-slate-400">· {{ c.companyName }}</span></p>
                  <p class="text-xs text-slate-500">Added {{ c.createdAt | date: 'medium' }} · {{ c.assignedToName }}</p>
                </div>
                <a routerLink="/leads" class="btn-secondary">Follow up</a>
              </li>
            }
          </ul>
        } @else { <p class="px-5 py-6 text-sm text-slate-500">No overdue leads. Nice work.</p> }
      </section>

      <section class="card mt-6 overflow-x-auto">
        <div class="px-5 py-4 border-b border-slate-200"><h2 class="font-semibold">Recent Deals</h2></div>
        <table class="min-w-full">
          <thead><tr><th class="th">Deal</th><th class="th">Contact</th><th class="th">Stage</th><th class="th text-right">Value</th></tr></thead>
          <tbody class="divide-y divide-slate-100">
            @for (x of d.recentDeals; track x.id) {
              <tr>
                <td class="td font-medium">{{ x.title }}</td><td class="td">{{ x.contactName }}</td>
                <td class="td">
                  <span class="badge" [class]="x.stage === 'Won' ? 'bg-emerald-100 text-emerald-700' : x.stage === 'Lost' ? 'bg-red-100 text-red-700' : 'bg-slate-100 text-slate-700'">{{ label[x.stage] }}</span>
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
  data = signal<Dashboard | null>(null);
  label = STAGE_LABEL;
  ngOnInit() { this.api.dashboard().subscribe(d => this.data.set(d)); }
}
