import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { AuthService, errorMessage } from '../core/auth';
import { CompanySettings, Invoice, PAYMENT_METHODS } from '../core/models';

@Component({
  selector: 'app-invoice-detail',
  imports: [CurrencyPipe, DatePipe, ReactiveFormsModule, RouterLink],
  template: `
    @if (inv(); as i) {
      <div class="no-print flex flex-wrap items-center gap-2 mb-6">
        <a routerLink="/invoices" class="btn-secondary">← Back</a>
        <div class="flex-1"></div>
        @if (i.status === 'Unpaid') { <a [routerLink]="['/invoices', i.id, 'edit']" class="btn-secondary">Edit</a> }
        @if (i.status === 'Unpaid' || i.status === 'PartiallyPaid') { <button class="btn-primary" (click)="openPay(i)">+ Add payment</button> }
        @if ((i.status === 'Paid' || i.status === 'PartiallyPaid') && auth.isAdmin()) {
          <a [routerLink]="['/invoices', i.id, 'edit']" class="btn-secondary">Adjust (Admin)</a>
        }
        @if (i.status !== 'Void' && auth.isAdmin()) { <button class="btn-danger" (click)="voidOpen.set(true)">Void</button> }
        <button class="btn-secondary" (click)="print()">Print</button>
      </div>
      @if (error()) { <p class="error mb-3">{{ error() }}</p> }

      <article class="card print-area p-8 max-w-3xl">
        <header class="flex justify-between items-start">
          <div>
            <h1 class="text-xl font-semibold">{{ company()?.companyName }}</h1>
            <p class="text-sm text-slate-500 whitespace-pre-line">{{ company()?.address }}</p>
          </div>
          <div class="text-right">
            <p class="text-2xl font-semibold">INVOICE</p>
            <p class="text-sm">{{ i.invoiceNumber }}</p>
            @if (i.status === 'Paid') { <span class="badge bg-emerald-100 text-emerald-700 mt-1">Paid (Locked)</span> }
            @else if (i.status === 'Void') { <span class="badge bg-red-100 text-danger mt-1">Void</span> }
            @else if (i.status === 'PartiallyPaid') { <span class="badge bg-sky-100 text-sky-700 mt-1">Partially Paid</span> }
            @else { <span class="badge bg-amber-100 text-amber-700 mt-1">Unpaid</span> }
          </div>
        </header>

        <section class="grid grid-cols-2 gap-4 mt-8 text-sm">
          <div><p class="label">Billed to</p><p class="font-medium">{{ i.contactName }}</p><p class="text-slate-500">{{ i.dealTitle }}</p></div>
          <div class="text-right">
            <p>Issued: {{ i.issueDate | date: 'mediumDate' }}</p>
            @if (i.dueDate) { <p>Due: {{ i.dueDate | date: 'mediumDate' }}</p> }
            @if (i.paidDate) { <p class="text-success">Paid: {{ i.paidDate | date: 'mediumDate' }} · {{ i.paymentMethod }}</p> }
          </div>
        </section>

        <table class="min-w-full mt-8">
          <thead><tr><th class="th">Description</th><th class="th text-right">Qty</th><th class="th text-right">Unit</th><th class="th text-right">Amount</th></tr></thead>
          <tbody class="divide-y divide-slate-100">
            @for (it of i.items; track it.id) {
              <tr>
                <td class="td">{{ it.description }} @if (it.isTaxExempt) { <span class="text-xs text-slate-400">(tax-exempt)</span> }</td>
                <td class="td text-right">{{ it.quantity }}</td>
                <td class="td text-right">{{ it.unitPrice | currency: i.currency }}</td>
                <td class="td text-right">{{ it.lineTotal | currency: i.currency }}</td>
              </tr>
            }
          </tbody>
        </table>

        <dl class="ml-auto max-w-xs mt-6 space-y-1 text-sm">
          <div class="flex justify-between"><dt>Subtotal</dt><dd>{{ i.subtotal | currency: i.currency }}</dd></div>
          <div class="flex justify-between"><dt>Tax ({{ i.taxRate }}%)</dt><dd>{{ i.taxAmount | currency: i.currency }}</dd></div>
          <div class="flex justify-between font-semibold text-base border-t border-slate-200 pt-2"><dt>Total</dt><dd>{{ i.total | currency: i.currency }}</dd></div>
          @if (i.amountPaid > 0) {
            <div class="flex justify-between text-success"><dt>Paid</dt><dd>{{ i.amountPaid | currency: i.currency }}</dd></div>
            <div class="flex justify-between font-semibold"><dt>Balance due</dt><dd>{{ i.balanceDue | currency: i.currency }}</dd></div>
          }
        </dl>
        @if (i.currency !== i.baseCurrency) {
          <p class="ml-auto max-w-xs mt-2 text-xs text-slate-500">Locked rate: 1 {{ i.currency }} = {{ i.lockedExchangeRate }} {{ i.baseCurrency }}
            (total ≈ {{ i.total * i.lockedExchangeRate | currency: i.baseCurrency }})</p>
        }
        <section class="mt-8">
          <h2 class="font-semibold text-sm mb-2">Payment history</h2>
          <table class="min-w-full">
            <thead><tr><th class="th">Date</th><th class="th">Method</th><th class="th">Reference</th><th class="th">Recorded by</th><th class="th text-right">Amount</th></tr></thead>
            <tbody class="divide-y divide-slate-100">
              @for (p of i.payments; track p.id) {
                <tr><td class="td">{{ p.paymentDate | date: 'mediumDate' }}</td><td class="td">{{ p.method }}</td><td class="td">{{ p.referenceNote }}</td>
                    <td class="td">{{ p.recordedByName }}</td><td class="td text-right">{{ p.amount | currency: i.currency }}</td></tr>
              } @empty { <tr><td class="td text-slate-500" colspan="5">No payments recorded.</td></tr> }
            </tbody>
          </table>
        </section>
        @if (i.voidReason) { <p class="mt-6 text-sm text-danger">Void reason: {{ i.voidReason }}</p> }
      </article>

      @if (payOpen()) {
        <div class="no-print fixed inset-0 bg-slate-900/40 flex items-center justify-center p-4 z-10">
          <form class="card w-full max-w-sm p-6 space-y-4" [formGroup]="payForm" (ngSubmit)="pay(i)">
            <h2 class="font-semibold">Add payment</h2>
            <p class="text-sm text-slate-500">Balance due: {{ i.balanceDue | currency: i.currency }}</p>
            <div><label class="label">Amount ({{ i.currency }})</label><input class="input" type="number" min="0.01" [max]="i.balanceDue" step="0.01" formControlName="amount" /></div>
            <div><label class="label">Payment date</label><input class="input" type="date" formControlName="paidDate" /></div>
            <div>
              <label class="label">Method</label>
              <select class="input" formControlName="method">
                @for (m of methods; track m) { <option [value]="m">{{ m }}</option> }
              </select>
            </div>
            <div><label class="label">Reference note (optional)</label><input class="input" maxlength="500" formControlName="note" /></div>
            <p class="text-xs text-slate-500">Once a payment is recorded, only an Admin can adjust or void this invoice.</p>
            @if (payError()) { <p class="error">{{ payError() }}</p> }
            <div class="flex justify-end gap-2">
              <button type="button" class="btn-secondary" (click)="payOpen.set(false)">Cancel</button>
              <button class="btn-primary" [disabled]="payForm.invalid">Confirm</button>
            </div>
          </form>
        </div>
      }
      @if (voidOpen()) {
        <div class="no-print fixed inset-0 bg-slate-900/40 flex items-center justify-center p-4 z-10">
          <form class="card w-full max-w-sm p-6 space-y-4" [formGroup]="voidForm" (ngSubmit)="doVoid(i)">
            <h2 class="font-semibold">Void {{ i.invoiceNumber }}</h2>
            <textarea class="input" rows="3" formControlName="reason" placeholder="Reason (required)"></textarea>
            <div class="flex justify-end gap-2">
              <button type="button" class="btn-secondary" (click)="voidOpen.set(false)">Cancel</button>
              <button class="btn-danger" [disabled]="voidForm.invalid">Void invoice</button>
            </div>
          </form>
        </div>
      }
    } @else { <p class="text-slate-500">Loading…</p> }
  `,
})
export class InvoiceDetailPage implements OnInit {
  private api = inject(ApiService);
  private fb = inject(FormBuilder);
  private route = inject(ActivatedRoute);
  auth = inject(AuthService);

  inv = signal<Invoice | null>(null);
  company = signal<CompanySettings | null>(null);
  error = signal('');
  payOpen = signal(false);
  voidOpen = signal(false);
  methods = PAYMENT_METHODS;

  payError = signal('');
  payForm = this.fb.nonNullable.group({
    amount: [0, [Validators.required, Validators.min(0.01)]],
    paidDate: [new Date().toISOString().substring(0, 10), Validators.required],
    method: [PAYMENT_METHODS[0], Validators.required],
    note: [''],
  });
  voidForm = this.fb.nonNullable.group({ reason: ['', [Validators.required, Validators.pattern(/\S/)]] });

  ngOnInit() {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    this.api.invoice(id).subscribe({ next: i => this.inv.set(i), error: e => this.error.set(errorMessage(e)) });
    this.api.settings().subscribe(s => this.company.set(s));
  }

  print() { window.print(); }

  openPay(i: Invoice) {
    this.payForm.reset({ amount: i.balanceDue, paidDate: new Date().toISOString().substring(0, 10), method: PAYMENT_METHODS[0], note: '' });
    this.payError.set('');
    this.payOpen.set(true);
  }

  pay(i: Invoice) {
    const { amount, paidDate, method, note } = this.payForm.getRawValue();
    this.api.recordPayment(i.id, { amount: Number(amount), paymentDate: new Date(paidDate).toISOString(), method, referenceNote: note.trim() || null }).subscribe({
      next: u => { this.inv.set(u); this.payOpen.set(false); this.error.set(''); },
      error: e => this.payError.set(errorMessage(e)),   // modal stays open so the message is next to the field
    });
  }

  doVoid(i: Invoice) {
    this.api.voidInvoice(i.id, this.voidForm.getRawValue().reason.trim()).subscribe({
      next: u => { this.inv.set(u); this.voidOpen.set(false); this.error.set(''); },
      error: e => { this.error.set(errorMessage(e)); this.voidOpen.set(false); },
    });
  }
}
