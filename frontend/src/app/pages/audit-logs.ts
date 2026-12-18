import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { errorMessage } from '../core/auth';
import { AuditLog } from '../core/models';

interface DiffRow { field: string; before: string; after: string; changed: boolean; }

const PAGE = 50;

/** Admin-only, read-only audit trail (SEC-10, Phase 2). Rows can be filtered and opened to see before/after data. */
@Component({
  selector: 'app-audit-logs',
  imports: [DatePipe, FormsModule],
  template: `
    <h1 class="text-2xl font-semibold mb-2">Audit Logs</h1>
    <p class="text-sm text-slate-500 mb-4">A read-only record of sensitive actions. Entries cannot be edited or deleted.</p>

    <form class="grid gap-2 sm:grid-cols-2 lg:grid-cols-6 mb-4" (ngSubmit)="apply()">
      <input class="input" name="action" placeholder="Action (exact)" [(ngModel)]="fAction" />
      <input class="input" name="entity" placeholder="Entity (e.g. Invoice)" [(ngModel)]="fEntity" />
      <input class="input" name="user" type="number" min="1" placeholder="User id" [(ngModel)]="fUser" />
      <input class="input" name="from" type="date" [(ngModel)]="fFrom" aria-label="From date" />
      <input class="input" name="to" type="date" [(ngModel)]="fTo" aria-label="To date" />
      <div class="flex gap-2"><button class="btn-primary">Filter</button><button type="button" class="btn-secondary" (click)="clear()">Clear</button></div>
    </form>
    @if (error()) { <p class="error mb-3">{{ error() }}</p> }

    <div class="card overflow-x-auto">
      <table class="min-w-full">
        <thead><tr><th class="th">When</th><th class="th">User</th><th class="th">Action</th><th class="th">Entity</th><th class="th">Details</th><th class="th">IP</th></tr></thead>
        <tbody class="divide-y divide-slate-100">
          @for (l of rows(); track l.id) {
            <tr class="cursor-pointer hover:bg-slate-50" (click)="open(l)">
              <td class="td whitespace-nowrap">{{ l.createdAt | date: 'medium' }}</td>
              <td class="td">{{ l.userName ?? (l.userId ? '#' + l.userId : '—') }}</td>
              <td class="td font-medium">{{ l.action }}</td>
              <td class="td">{{ l.entity }}{{ l.entityId ? ' #' + l.entityId : '' }}</td>
              <td class="td max-w-xs truncate">{{ l.details }}</td>
              <td class="td">{{ l.ipAddress }}</td>
            </tr>
          } @empty { <tr><td class="td text-slate-500" colspan="6">No audit entries match.</td></tr> }
        </tbody>
      </table>
    </div>
    @if (more()) { <div class="mt-3"><button class="btn-secondary" (click)="loadMore()">Load more</button></div> }

    @if (selected(); as s) {
      <div class="fixed inset-0 bg-slate-900/40 z-10 flex justify-end" (click)="selected.set(null)">
        <aside class="bg-white w-full max-w-xl h-full overflow-y-auto p-6 space-y-4 shadow-xl" (click)="$event.stopPropagation()">
          <div class="flex items-start justify-between">
            <div>
              <h2 class="font-semibold">{{ s.action }}</h2>
              <p class="text-xs text-slate-500">{{ s.createdAt | date: 'medium' }} · {{ s.userName ?? (s.userId ? '#' + s.userId : 'system') }}{{ s.ipAddress ? ' · ' + s.ipAddress : '' }}</p>
            </div>
            <button class="btn-secondary" (click)="selected.set(null)">Close</button>
          </div>
          @if (s.details) { <p class="text-sm">{{ s.details }}</p> }

          @if (diff().length) {
            <table class="min-w-full text-sm">
              <thead><tr><th class="th">Field</th><th class="th">Before</th><th class="th">After</th></tr></thead>
              <tbody class="divide-y divide-slate-100">
                @for (d of diff(); track d.field) {
                  <tr [class.bg-amber-50]="d.changed">
                    <td class="td font-medium">{{ d.field }}</td>
                    <td class="td break-all" [class.line-through]="d.changed">{{ d.before }}</td>
                    <td class="td break-all" [class.font-semibold]="d.changed">{{ d.after }}</td>
                  </tr>
                }
              </tbody>
            </table>
          }
          @if (s.metadataJson) {
            <div>
              <p class="label">Raw data</p>
              <pre class="text-xs bg-slate-50 rounded-lg p-3 overflow-x-auto whitespace-pre-wrap break-all">{{ pretty() }}</pre>
            </div>
          } @else { <p class="text-sm text-slate-500">No extra data was recorded for this entry.</p> }
        </aside>
      </div>
    }
  `,
})
export class AuditLogsPage implements OnInit {
  private api = inject(ApiService);

  rows = signal<AuditLog[]>([]);
  more = signal(false);
  error = signal('');
  selected = signal<AuditLog | null>(null);
  diff = signal<DiffRow[]>([]);
  pretty = signal('');

  fAction = ''; fEntity = ''; fUser: number | null = null; fFrom = ''; fTo = '';

  ngOnInit() { this.apply(); }

  private params(beforeId?: number) {
    return {
      action: this.fAction.trim() || undefined, entity: this.fEntity.trim() || undefined,
      userId: this.fUser || undefined, from: this.fFrom || undefined, to: this.fTo || undefined,
      beforeId, take: PAGE,
    };
  }

  apply() {
    this.error.set('');
    this.api.auditLogs(this.params()).subscribe({
      next: r => { this.rows.set(r); this.more.set(r.length === PAGE); },
      error: e => this.error.set(errorMessage(e)),
    });
  }

  clear() { this.fAction = this.fEntity = this.fFrom = this.fTo = ''; this.fUser = null; this.apply(); }

  loadMore() {
    const last = this.rows().at(-1);
    if (!last) return;
    this.api.auditLogs(this.params(last.id)).subscribe({
      next: r => { this.rows.update(x => [...x, ...r]); this.more.set(r.length === PAGE); },
      error: e => this.error.set(errorMessage(e)),
    });
  }

  open(l: AuditLog) {
    this.selected.set(l);
    this.diff.set([]); this.pretty.set('');
    if (!l.metadataJson) return;
    try {
      const data = JSON.parse(l.metadataJson);
      this.pretty.set(JSON.stringify(data, null, 2));
      const b = data?.before, a = data?.after;
      if (b && a && typeof b === 'object' && typeof a === 'object') {
        const keys = [...new Set([...Object.keys(b), ...Object.keys(a)])];
        const show = (v: unknown) => v === undefined || v === null ? '—' : typeof v === 'object' ? JSON.stringify(v) : String(v);
        this.diff.set(keys.map(k => ({ field: k, before: show(b[k]), after: show(a[k]), changed: JSON.stringify(b[k]) !== JSON.stringify(a[k]) })));
      }
    } catch { this.pretty.set(l.metadataJson); }
  }
}
