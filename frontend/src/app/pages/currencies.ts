import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { errorMessage } from '../core/auth';
import { Currency, JobResult, ReminderLog, ReminderStatus } from '../core/models';

interface Row extends Currency { editSymbol: string; editRate: number; editActive: boolean; }

/** US-2.6: Admin-managed exchange rates. A rate is copied onto each invoice when it is created and never changes after. */
@Component({
  selector: 'app-currencies',
  imports: [FormsModule, DatePipe],
  template: `
    <h1 class="text-2xl font-semibold mb-2">Currencies &amp; Reminders</h1>
    <p class="text-sm text-slate-500 mb-6">
      Rate = how many units of the base currency one unit of the currency is worth. A new rate applies to new invoices only:
      every invoice keeps the rate it was created with.
    </p>

    @if (error()) { <p class="error mb-3">{{ error() }}</p> }
    @if (message()) { <p class="text-sm text-success mb-3">{{ message() }}</p> }

    <section class="card overflow-x-auto max-w-4xl">
      <table class="min-w-full">
        <thead>
          <tr><th class="th">Code</th><th class="th">Symbol</th><th class="th">Rate to base</th><th class="th">Active</th><th class="th text-right">Actions</th></tr>
        </thead>
        <tbody class="divide-y divide-slate-100">
          @for (r of rows(); track r.code) {
            <tr>
              <td class="td font-medium">{{ r.code }} @if (r.isBase) { <span class="badge bg-slate-100 text-slate-600 ml-1">Base</span> }</td>
              <td class="td"><input class="input py-1 w-20" [name]="'sym' + r.code" maxlength="5" [(ngModel)]="r.editSymbol" /></td>
              <td class="td">
                @if (r.isBase) { <span class="text-slate-500">1 (fixed)</span> }
                @else { <input class="input py-1 w-36" type="number" min="0.000001" step="0.000001" [name]="'rate' + r.code" [(ngModel)]="r.editRate" /> }
              </td>
              <td class="td">
                @if (r.isBase) { <span class="text-slate-500">Always</span> }
                @else { <input type="checkbox" [name]="'act' + r.code" [(ngModel)]="r.editActive" /> }
              </td>
              <td class="td text-right"><button class="btn-primary" [disabled]="!dirty(r)" (click)="save(r)">Save</button></td>
            </tr>
          }
        </tbody>
      </table>

      <form class="grid gap-2 sm:grid-cols-[6rem_6rem_1fr_auto] border-t border-slate-200 p-4" (ngSubmit)="add()">
        <input class="input uppercase" name="newCode" maxlength="3" placeholder="Code (USD)" [(ngModel)]="newCode" />
        <input class="input" name="newSymbol" maxlength="5" placeholder="Symbol" [(ngModel)]="newSymbol" />
        <input class="input" name="newRate" type="number" min="0.000001" step="0.000001" placeholder="Rate to base" [(ngModel)]="newRate" />
        <button class="btn-primary whitespace-nowrap" [disabled]="!canAdd()">+ Add currency</button>
      </form>
    </section>

    <h2 class="text-xl font-semibold mt-10 mb-2">Reminders</h2>
    @if (rem(); as r) {
      <p class="text-sm mb-3 rounded-lg px-3 py-2 max-w-4xl" [class]="r.liveMode ? 'bg-red-50 text-danger' : 'bg-amber-50 text-amber-700'">
        {{ r.liveMode ? 'Live mode: enabled reminders are really sent.' : 'Dry-run: reminders are logged here, nothing is sent. Set ENABLE_LIVE_NOTIFICATIONS=true on the server to go live.' }}
      </p>
      <section class="card p-4 max-w-4xl space-y-3">
        <label class="flex items-center gap-2 text-sm"><input type="checkbox" name="em" [(ngModel)]="emailOn" /> Email reminders
          <span class="text-slate-500">(sales rep lead alerts, overdue invoice notices to clients)</span></label>
        <label class="flex items-center gap-2 text-sm"><input type="checkbox" name="wa" [(ngModel)]="waOn" /> WhatsApp reminders
          <span class="text-slate-500">(overdue invoice notices; live sending needs a provider)</span></label>
        <div class="flex flex-wrap gap-2 items-center">
          <button class="btn-primary" [disabled]="emailOn === r.emailEnabled && waOn === r.whatsAppEnabled" (click)="saveReminders()">Save</button>
          <button class="btn-secondary" (click)="run('lead-sla')">Run lead check now</button>
          <button class="btn-secondary" (click)="run('overdue-invoices')">Run invoice check now</button>
          @if (runMsg()) { <span class="text-sm text-slate-600">{{ runMsg() }}</span> }
        </div>
      </section>
    }

    <section class="card overflow-x-auto max-w-4xl mt-4">
      <table class="min-w-full">
        <thead><tr><th class="th">When</th><th class="th">Type</th><th class="th">Id</th><th class="th">Channel</th><th class="th">Recipient</th><th class="th">Status</th></tr></thead>
        <tbody class="divide-y divide-slate-100">
          @for (l of logs(); track l.id) {
            <tr><td class="td">{{ l.sentAt | date: 'medium' }}</td><td class="td">{{ l.entityType === 'LEAD_SLA' ? 'Lead SLA' : 'Overdue invoice' }}</td>
                <td class="td">{{ l.entityId }}</td><td class="td">{{ l.channel }}</td><td class="td">{{ l.recipient }}</td><td class="td">{{ l.status }}</td></tr>
          } @empty { <tr><td class="td text-slate-500" colspan="6">No reminders logged yet.</td></tr> }
        </tbody>
      </table>
    </section>
  `,
})
export class CurrenciesPage implements OnInit {
  private api = inject(ApiService);

  rows = signal<Row[]>([]);
  error = signal('');
  message = signal('');
  rem = signal<ReminderStatus | null>(null);
  logs = signal<ReminderLog[]>([]);
  runMsg = signal('');
  emailOn = false;
  waOn = false;
  newCode = '';
  newSymbol = '';
  newRate: number | null = null;

  ngOnInit() { this.load(); this.loadReminders(); }

  private loadReminders() {
    this.api.reminderStatus().subscribe({
      next: s => { this.rem.set(s); this.emailOn = s.emailEnabled; this.waOn = s.whatsAppEnabled; },
      error: e => this.error.set(errorMessage(e)),
    });
    this.api.reminderLogs().subscribe(l => this.logs.set(l));
  }

  saveReminders() {
    this.error.set(''); this.message.set('');
    this.api.saveReminderSettings(this.emailOn, this.waOn).subscribe({
      next: s => { this.rem.set(s); this.message.set('Reminder settings saved.'); },
      error: e => this.error.set(errorMessage(e)),
    });
  }

  run(job: 'lead-sla' | 'overdue-invoices') {
    this.error.set(''); this.runMsg.set('Running…');
    this.api.runReminderJob(job).subscribe({
      next: (r: JobResult) => { this.runMsg.set(`Checked ${r.checked}, sent ${r.sent}, skipped ${r.skipped}.`); this.loadReminders(); },
      error: e => { this.runMsg.set(''); this.error.set(errorMessage(e)); },
    });
  }

  private load() {
    this.api.currencies().subscribe({
      next: list => this.rows.set(list.map(c => ({ ...c, editSymbol: c.symbol, editRate: c.exchangeRateToBase, editActive: c.isActive }))),
      error: e => this.error.set(errorMessage(e)),
    });
  }

  dirty(r: Row) { return r.editSymbol !== r.symbol || Number(r.editRate) !== r.exchangeRateToBase || r.editActive !== r.isActive; }

  canAdd() { return /^[A-Za-z]{3}$/.test(this.newCode.trim()) && !!this.newSymbol.trim() && Number(this.newRate) > 0; }

  add() {
    this.error.set(''); this.message.set('');
    if (!this.canAdd()) return;
    this.api.addCurrency({ code: this.newCode.trim().toUpperCase(), symbol: this.newSymbol.trim(), exchangeRateToBase: Number(this.newRate) }).subscribe({
      next: c => { this.message.set(`${c.code} added.`); this.newCode = ''; this.newSymbol = ''; this.newRate = null; this.load(); },
      error: e => this.error.set(errorMessage(e)),
    });
  }

  save(r: Row) {
    this.error.set(''); this.message.set('');
    this.api.updateCurrency(r.code, { symbol: r.editSymbol.trim(), exchangeRateToBase: Number(r.editRate), isActive: r.editActive }).subscribe({
      next: () => { this.message.set(`${r.code} saved. New invoices will use this rate.`); this.load(); },
      error: e => this.error.set(errorMessage(e)),
    });
  }
}
