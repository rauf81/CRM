import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { Invoice } from '../core/models';

@Component({
  selector: 'app-invoices',
  imports: [CurrencyPipe, DatePipe, RouterLink],
  template: `
    <div class="flex items-center justify-between mb-6">
      <h1 class="text-2xl font-semibold">Invoices</h1>
      <a routerLink="/invoices/new" class="btn-primary">+ New invoice</a>
    </div>
    <div class="card overflow-x-auto">
      <table class="min-w-full">
        <thead><tr>
          <th class="th">Number</th><th class="th">Deal / Contact</th><th class="th">Issued</th>
          <th class="th">Status</th><th class="th text-right">Total</th>
        </tr></thead>
        <tbody class="divide-y divide-slate-100">
          @for (i of invoices(); track i.id) {
            <tr class="hover:bg-slate-50">
              <td class="td font-medium"><a [routerLink]="['/invoices', i.id]" class="text-primary hover:underline">{{ i.invoiceNumber }}</a></td>
              <td class="td">{{ i.dealTitle }}<br /><span class="text-slate-400">{{ i.contactName }}</span></td>
              <td class="td">{{ i.issueDate | date: 'mediumDate' }}</td>
              <td class="td">
                <span class="badge" [class]="i.status === 'Paid' ? 'bg-emerald-100 text-emerald-700' : i.status === 'Void' ? 'bg-slate-200 text-slate-600' : 'bg-amber-100 text-amber-700'">
                  {{ i.status === 'Paid' ? 'Paid (Locked)' : i.status }}
                </span>
              </td>
              <td class="td text-right font-medium">{{ i.total | currency: i.currency }}</td>
            </tr>
          } @empty { <tr><td class="td text-slate-500" colspan="5">No invoices yet.</td></tr> }
        </tbody>
      </table>
    </div>
  `,
})
export class InvoicesPage implements OnInit {
  private api = inject(ApiService);
  invoices = signal<Invoice[]>([]);
  ngOnInit() { this.api.invoices().subscribe(i => this.invoices.set(i)); }
}
