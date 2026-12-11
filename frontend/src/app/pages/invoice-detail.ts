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
        @if (i.status === 'Unpaid') {
          <a [routerLink]="['/invoices', i.id, 'edit']" class="btn-secondary">Edit</a>
          <button class="btn-primary" (click)="payOpen.set(true)">Mark as Paid</button>
        }
        @if (i.status === 'Paid' && auth.isAdmin()) {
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
        </dl>
        @if (i.voidReason) { <p class="mt-6 text-sm text-danger">Void reason: {{ i.voidReason }}</p> }
      </article>

      @if (payOpen()) {
        <div class="no-print fixed inset-0 bg-slate-900/40 flex items-center justify-center p-4 z-10">
          <form class="card w-full max-w-sm p-6 space-y-4" [formGroup]="payForm" (ngSubmit)="pay(i)">
            <h2 class="font-semibold">Record payment</h2>
            <div><label class="label">Payment date</label><input class="input" type="date" formControlName="paidDate" /></div>
            <div>
              <label class="label">Method</label>
              <select class="input" formControlName="method">
                @for (m of methods; track m) { <option [value]="m">{{ m }}</option> }
              </select>
            </div>
            <p class="text-xs text-slate-500">Once paid, only an Admin can adjust or void this invoice.</p>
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

  payForm = this.fb.nonNullable.group({
    paidDate: [new Date().toISOString().substring(0, 10), Validators.required],
    method: [PAYMENT_METHODS[0], Validators.required],
  });
  voidForm = this.fb.nonNullable.group({ reason: ['', [Validators.required, Validators.pattern(/\S/)]] });

  ngOnInit() {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    this.api.invoice(id).subscribe({ next: i => this.inv.set(i), error: e => this.error.set(errorMessage(e)) });
    this.api.settings().subscribe(s => this.company.set(s));
  }

  print() { window.print(); }

  pay(i: Invoice) {
    const { paidDate, method } = this.payForm.getRawValue();
    this.api.payInvoice(i.id, method, new Date(paidDate).toISOString()).subscribe({
      next: u => { this.inv.set(u); this.payOpen.set(false); this.error.set(''); },
      error: e => { this.error.set(errorMessage(e)); this.payOpen.set(false); },
    });
  }

  doVoid(i: Invoice) {
    this.api.voidInvoice(i.id, this.voidForm.getRawValue().reason.trim()).subscribe({
      next: u => { this.inv.set(u); this.voidOpen.set(false); this.error.set(''); },
      error: e => { this.error.set(errorMessage(e)); this.voidOpen.set(false); },
    });
  }
}
