import { CurrencyPipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { AuthService, errorMessage } from '../core/auth';
import { Contact, Deal, PipelineStage } from '../core/models';

@Component({
  selector: 'app-deals',
  imports: [CurrencyPipe, ReactiveFormsModule],
  template: `
    <div class="flex items-center justify-between mb-6">
      <h1 class="text-2xl font-semibold">Deals Pipeline</h1>
      <div class="flex gap-2">
        <div class="inline-flex rounded-lg border border-slate-300 overflow-hidden">
          <button class="px-3 py-2 text-sm" [class]="view() === 'board' ? 'bg-primary text-white' : 'bg-white'" (click)="view.set('board')">Board</button>
          <button class="px-3 py-2 text-sm" [class]="view() === 'table' ? 'bg-primary text-white' : 'bg-white'" (click)="view.set('table')">Table</button>
        </div>
        @if (auth.isAdmin()) { <button class="btn-secondary" (click)="exportCsv()">Export CSV</button> }
        <button class="btn-primary" (click)="openNew()">+ New deal</button>
      </div>
    </div>
    @if (error()) { <p class="error mb-3">{{ error() }}</p> }

    @if (view() === 'board') {
      <div class="grid gap-4 overflow-x-auto" [style.grid-template-columns]="'repeat(' + stages().length + ', minmax(14rem, 1fr))'">
        @for (s of stages(); track s.id) {
          <div class="bg-slate-100 rounded-xl p-3 min-h-64"
               (dragover)="$event.preventDefault()" (drop)="drop(s)">
            <div class="flex items-center justify-between mb-3">
              <h3 class="text-sm font-semibold" [class]="s.isSystemLocked && s.name === 'Won' ? 'text-success' : s.isSystemLocked && s.name === 'Lost' ? 'text-danger' : 'text-slate-700'">{{ s.name }}</h3>
              <span class="text-xs text-slate-500">{{ byStage()[s.id].length }}</span>
            </div>
            <div class="space-y-2">
              @for (d of byStage()[s.id]; track d.id) {
                <div class="card p-3 cursor-grab" draggable="true" (dragstart)="dragging = d">
                  <p class="text-sm font-medium">{{ d.title }}</p>
                  <p class="text-xs text-slate-500">{{ d.contactName }}</p>
                  <p class="text-sm mt-1 font-semibold">{{ d.value | currency }}</p>
                  @if (d.lossReason) { <p class="text-xs text-danger mt-1">Reason: {{ d.lossReason }}</p> }
                  <select class="input mt-2 text-xs py-1" (change)="request(d, +$any($event.target).value); $any($event.target).value = d.stageId">
                    @for (o of stages(); track o.id) { <option [value]="o.id" [selected]="o.id === d.stageId">{{ o.name }}</option> }
                  </select>
                </div>
              }
            </div>
          </div>
        }
      </div>
    } @else {
      <div class="card overflow-x-auto">
        <table class="min-w-full">
          <thead><tr><th class="th">Deal</th><th class="th">Contact</th><th class="th">Owner</th><th class="th">Stage</th><th class="th text-right">Value</th></tr></thead>
          <tbody class="divide-y divide-slate-100">
            @for (d of deals(); track d.id) {
              <tr>
                <td class="td font-medium">{{ d.title }}</td><td class="td">{{ d.contactName }}</td><td class="td">{{ d.assignedToName }}</td>
                <td class="td">
                  <select class="input py-1" (change)="request(d, +$any($event.target).value); $any($event.target).value = d.stageId">
                    @for (o of stages(); track o.id) { <option [value]="o.id" [selected]="o.id === d.stageId">{{ o.name }}</option> }
                  </select>
                  @if (d.lossReason) { <p class="text-xs text-danger mt-1">{{ d.lossReason }}</p> }
                </td>
                <td class="td text-right">{{ d.value | currency }}</td>
              </tr>
            } @empty { <tr><td class="td text-slate-500" colspan="5">No deals yet.</td></tr> }
          </tbody>
        </table>
      </div>
    }

    <!-- D-05: loss reason is mandatory -->
    @if (lossFor(); as d) {
      <div class="fixed inset-0 bg-slate-900/40 flex items-center justify-center p-4 z-10">
        <form class="card w-full max-w-md p-6 space-y-4" [formGroup]="lossForm" (ngSubmit)="confirmLoss(d)">
          <h2 class="font-semibold">Why was “{{ d.title }}” lost?</h2>
          <textarea class="input" rows="3" formControlName="reason" placeholder="Loss reason (required)"></textarea>
          @if (modalError()) { <p class="error">{{ modalError() }}</p> }
          <div class="flex justify-end gap-2">
            <button type="button" class="btn-secondary" (click)="lossFor.set(null)">Cancel</button>
            <button class="btn-danger" [disabled]="lossForm.invalid">Mark as Lost</button>
          </div>
        </form>
      </div>
    }

    @if (newOpen()) {
      <div class="fixed inset-0 bg-slate-900/40 flex items-center justify-center p-4 z-10">
        <form class="card w-full max-w-md p-6 space-y-4" [formGroup]="newForm" (ngSubmit)="create()">
          <h2 class="font-semibold">New deal</h2>
          <div><label class="label">Title</label><input class="input" formControlName="title" /></div>
          <div><label class="label">Value</label><input class="input" type="number" min="0" formControlName="value" /></div>
          <div>
            <label class="label">Contact</label>
            <select class="input" formControlName="contactId">
              <option [ngValue]="null" disabled>Select a contact…</option>
              @for (c of contacts(); track c.id) { <option [ngValue]="c.id">{{ c.fullName }} ({{ c.companyName }})</option> }
            </select>
          </div>
          @if (modalError()) { <p class="error">{{ modalError() }}</p> }
          <div class="flex justify-end gap-2">
            <button type="button" class="btn-secondary" (click)="newOpen.set(false)">Cancel</button>
            <button class="btn-primary" [disabled]="newForm.invalid">Create</button>
          </div>
        </form>
      </div>
    }
  `,
})
export class DealsPage implements OnInit {
  private api = inject(ApiService);
  private fb = inject(FormBuilder);
  auth = inject(AuthService);

  stages = signal<PipelineStage[]>([]);
  lostStage = computed(() => this.stages().find(s => s.isSystemLocked && s.name === 'Lost'));
  view = signal<'board' | 'table'>('board');
  deals = signal<Deal[]>([]);
  contacts = signal<Contact[]>([]);
  error = signal('');
  exportCsv() {
    this.api.exportCsv('deals').subscribe({
      next: b => ApiService.saveBlob(b, `deals-${new Date().toISOString().substring(0, 10)}.csv`),
      error: e => this.error.set(errorMessage(e)),
    });
  }
  modalError = signal('');
  lossFor = signal<Deal | null>(null);
  newOpen = signal(false);
  dragging: Deal | null = null;

  byStage = computed(() => {
    const m: Record<number, Deal[]> = Object.fromEntries(this.stages().map(s => [s.id, [] as Deal[]]));
    for (const d of this.deals()) (m[d.stageId] ??= []).push(d);
    return m;
  });

  lossForm = this.fb.nonNullable.group({ reason: ['', [Validators.required, Validators.pattern(/\S/)]] });
  newForm = this.fb.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    value: [0, [Validators.required, Validators.min(0)]],
    contactId: [null as number | null, Validators.required],
  });

  ngOnInit() { this.load(); this.api.contacts().subscribe(c => this.contacts.set(c)); this.api.pipelineStages().subscribe(s => this.stages.set(s)); }
  load() { this.api.deals().subscribe(d => this.deals.set(d)); }

  drop(stage: PipelineStage) {
    const d = this.dragging;
    this.dragging = null;
    if (d) this.request(d, stage.id);
  }

  /** Moves a deal; Lost first opens the mandatory reason modal. */
  request(d: Deal, stageId: number) {
    this.error.set('');
    if (stageId === d.stageId) return;
    if (stageId === this.lostStage()?.id) {
      this.modalError.set('');
      this.lossForm.reset({ reason: '' });
      this.lossFor.set(d);
      return;
    }
    this.move(d, stageId, null);
  }

  confirmLoss(d: Deal) {
    if (this.lossForm.invalid) return;
    this.move(d, this.lostStage()!.id, this.lossForm.getRawValue().reason.trim());
  }

  private move(d: Deal, stageId: number, reason: string | null) {
    this.api.moveDeal(d.id, stageId, reason).subscribe({
      next: u => { this.deals.update(list => list.map(x => (x.id === u.id ? u : x))); this.lossFor.set(null); },
      error: e => { const m = errorMessage(e); this.lossFor() ? this.modalError.set(m) : this.error.set(m); },
    });
  }

  openNew() { this.modalError.set(''); this.newForm.reset({ title: '', value: 0, contactId: null }); this.newOpen.set(true); }

  create() {
    if (this.newForm.invalid) return;
    const v = this.newForm.getRawValue();
    this.api.createDeal({ title: v.title!, value: Number(v.value), contactId: v.contactId! }).subscribe({
      next: () => { this.newOpen.set(false); this.load(); },
      error: e => this.modalError.set(errorMessage(e)),
    });
  }
}
