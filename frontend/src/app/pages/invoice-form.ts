import { CurrencyPipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { map, startWith } from 'rxjs';
import { ApiService } from '../core/api.service';
import { errorMessage } from '../core/auth';
import { Currency, Deal } from '../core/models';

/** US-06: itemized builder with live subtotal/tax (D-04: default rate, per-item exempt). */
@Component({
  selector: 'app-invoice-form',
  imports: [CurrencyPipe, ReactiveFormsModule, RouterLink],
  template: `
    <h1 class="text-2xl font-semibold mb-6">{{ editId ? 'Edit invoice' : 'New invoice' }}</h1>
    <form class="card p-6 space-y-6 max-w-4xl" [formGroup]="form" (ngSubmit)="save()">
      <div class="grid gap-4 sm:grid-cols-2">
        <div>
          <label class="label">Deal</label>
          <select class="input" formControlName="dealId">
            <option [ngValue]="null" disabled>Select a deal…</option>
            @for (d of deals(); track d.id) { <option [ngValue]="d.id">{{ d.title }} — {{ d.contactName }}</option> }
          </select>
        </div>
        <div><label class="label">Due date</label><input class="input" type="date" formControlName="dueDate" /></div>
        <div>
          <label class="label">Currency</label>
          <select class="input" formControlName="currencyCode" (change)="currency.set($any($event.target).value)">
            @for (c of currencies(); track c.code) { <option [value]="c.code">{{ c.code }} ({{ c.symbol }})</option> }
          </select>
          @if (rateNote()) { <p class="text-xs text-slate-500 mt-1">{{ rateNote() }}</p> }
        </div>
      </div>

      <div>
        <div class="flex items-center justify-between mb-2">
          <h2 class="font-semibold text-sm">Line items</h2>
          <button type="button" class="btn-secondary" (click)="addItem()">+ Add item</button>
        </div>
        <div class="hidden sm:grid grid-cols-12 gap-2 text-xs text-slate-500 mb-1">
          <span class="col-span-5">Description</span><span class="col-span-2">Qty</span>
          <span class="col-span-2">Unit price</span><span class="col-span-2">Tax-exempt</span>
        </div>
        <div formArrayName="items" class="space-y-2">
          @for (g of items.controls; track g; let i = $index) {
            <div [formGroupName]="i" class="grid grid-cols-12 gap-2 items-center">
              <input class="input col-span-12 sm:col-span-5" formControlName="description" placeholder="Description" />
              <input class="input col-span-4 sm:col-span-2" type="number" min="0.01" step="any" formControlName="quantity" />
              <input class="input col-span-4 sm:col-span-2" type="number" min="0" step="any" formControlName="unitPrice" />
              <label class="col-span-3 sm:col-span-2 flex items-center gap-2 text-sm"><input type="checkbox" formControlName="isTaxExempt" /> Exempt</label>
              <button type="button" class="col-span-1 text-slate-400 hover:text-danger" (click)="removeItem(i)" [disabled]="items.length === 1" aria-label="Remove item">✕</button>
            </div>
          }
        </div>
      </div>

      <dl class="ml-auto max-w-xs space-y-1 text-sm">
        <div class="flex justify-between"><dt>Subtotal</dt><dd>{{ totals().subtotal | currency: currency() }}</dd></div>
        <div class="flex justify-between"><dt>Tax ({{ taxRate() }}%)</dt><dd>{{ totals().tax | currency: currency() }}</dd></div>
        <div class="flex justify-between font-semibold text-base border-t border-slate-200 pt-2"><dt>Total</dt><dd>{{ totals().total | currency: currency() }}</dd></div>
      </dl>

      @if (error()) { <p class="error">{{ error() }}</p> }
      <div class="flex justify-end gap-2">
        <a routerLink="/invoices" class="btn-secondary">Cancel</a>
        <button class="btn-primary" [disabled]="form.invalid || busy()">Save invoice</button>
      </div>
    </form>
  `,
})
export class InvoiceFormPage implements OnInit {
  private api = inject(ApiService);
  private fb = inject(FormBuilder);
  private router = inject(Router);
  private route = inject(ActivatedRoute);

  editId = Number(this.route.snapshot.paramMap.get('id')) || null;
  deals = signal<Deal[]>([]);
  taxRate = signal(0);
  currency = signal('USD');
  currencies = signal<Currency[]>([]);
  baseCurrency = signal('USD');
  rateNote = computed(() => {
    const c = this.currencies().find(x => x.code === this.currency());
    return c && !c.isBase ? `Rate locked when you save: 1 ${c.code} = ${c.exchangeRateToBase} ${this.baseCurrency()}` : '';
  });
  error = signal('');
  busy = signal(false);

  form = this.fb.group({
    dealId: [null as number | null, Validators.required],
    dueDate: [''],
    currencyCode: [''],
    items: this.fb.array([this.newItem()]),
  });
  get items() { return this.form.controls.items as FormArray; }

  private value = toSignal(this.form.valueChanges.pipe(startWith(null), map(() => this.form.getRawValue())), { initialValue: this.form.getRawValue() });

  /** Mirrors the server: tax only on non-exempt lines at the default rate. */
  totals = computed(() => {
    const rows = this.value().items ?? [];
    const line = (r: { quantity: number | null; unitPrice: number | null }) => (Number(r.quantity) || 0) * (Number(r.unitPrice) || 0);
    const subtotal = rows.reduce((s, r) => s + line(r), 0);
    const taxable = rows.filter(r => !r.isTaxExempt).reduce((s, r) => s + line(r), 0);
    const tax = Math.round(taxable * this.taxRate()) / 100;
    return { subtotal, tax, total: subtotal + tax };
  });

  private newItem(it?: { description: string; quantity: number; unitPrice: number; isTaxExempt: boolean }) {
    return this.fb.group({
      description: [it?.description ?? '', [Validators.required, Validators.maxLength(300)]],
      quantity: [it?.quantity ?? 1, [Validators.required, Validators.min(0.01)]],
      unitPrice: [it?.unitPrice ?? 0, [Validators.required, Validators.min(0)]],
      isTaxExempt: [it?.isTaxExempt ?? false],
    });
  }
  addItem() { this.items.push(this.newItem()); }
  removeItem(i: number) { if (this.items.length > 1) this.items.removeAt(i); }

  ngOnInit() {
    this.api.deals().subscribe(d => this.deals.set(d));
    this.api.currencies().subscribe(c => this.currencies.set(c));
    this.api.settings().subscribe(s => {
      this.taxRate.set(s.defaultTaxRate); this.baseCurrency.set(s.currency);
      if (!this.editId) { this.currency.set(s.currency); this.form.patchValue({ currencyCode: s.currency }); }
    });
    if (this.editId) {
      this.api.invoice(this.editId).subscribe(inv => {
        if (inv.status !== 'Unpaid') { this.router.navigate(['/invoices', inv.id]); return; }
        this.taxRate.set(inv.taxRate); // keep the snapshot rate when editing
        this.currency.set(inv.currency);
        this.form.patchValue({ currencyCode: inv.currency });
        this.items.clear();
        inv.items.forEach(it => this.items.push(this.newItem(it)));
        this.form.patchValue({ dealId: inv.dealId, dueDate: inv.dueDate?.substring(0, 10) ?? '' });
        this.form.controls.dealId.disable();
        this.form.controls.currencyCode.disable();   // locked after creation
      });
    }
  }

  save() {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const payload = {
      dealId: v.dealId!,
      dueDate: v.dueDate ? new Date(v.dueDate).toISOString() : null,
      currencyCode: this.editId ? null : v.currencyCode || null,
      items: (v.items as { description: string; quantity: number; unitPrice: number; isTaxExempt: boolean }[]).map(x => ({
        description: x.description, quantity: Number(x.quantity), unitPrice: Number(x.unitPrice), isTaxExempt: !!x.isTaxExempt,
      })),
    };
    this.busy.set(true);
    const call = this.editId ? this.api.updateInvoice(this.editId, payload) : this.api.createInvoice(payload);
    call.subscribe({
      next: inv => this.router.navigate(['/invoices', inv.id]),
      error: e => { this.error.set(errorMessage(e)); this.busy.set(false); },
    });
  }
}
