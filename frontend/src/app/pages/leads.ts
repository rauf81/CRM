import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { AuthService, errorMessage } from '../core/auth';
import { ActivityNote, Contact, User } from '../core/models';

@Component({
  selector: 'app-leads',
  imports: [DatePipe, ReactiveFormsModule],
  template: `
    <div class="flex items-center justify-between mb-6">
      <h1 class="text-2xl font-semibold">Leads &amp; Contacts</h1>
      <button class="btn-primary" (click)="openForm(null)">+ New contact</button>
    </div>

    <div class="card overflow-x-auto">
      <table class="min-w-full">
        <thead><tr>
          <th class="th">Name</th><th class="th">Company</th><th class="th">Email / Phone</th>
          <th class="th">Owner</th><th class="th">Last contacted</th><th class="th"></th>
        </tr></thead>
        <tbody class="divide-y divide-slate-100">
          @for (c of contacts(); track c.id) {
            <tr [class.bg-red-50]="c.isOverdue">
              <td class="td font-medium">
                {{ c.fullName }}
                @if (c.isOverdue) { <span class="badge bg-red-100 text-danger ml-2">Overdue</span> }
              </td>
              <td class="td">{{ c.companyName }}</td>
              <td class="td">{{ c.email }}<br /><span class="text-slate-400">{{ c.phone }}</span></td>
              <td class="td">{{ c.assignedToName }}</td>
              <td class="td">{{ c.lastContactedAt ? (c.lastContactedAt | date: 'medium') : 'Never' }}</td>
              <td class="td text-right whitespace-nowrap">
                <button class="btn-secondary mr-2" (click)="openActivity(c)">Log activity</button>
                <button class="btn-secondary" (click)="openForm(c)">Edit</button>
              </td>
            </tr>
          } @empty { <tr><td class="td text-slate-500" colspan="6">No contacts yet.</td></tr> }
        </tbody>
      </table>
    </div>

    @if (formOpen()) {
      <div class="fixed inset-0 bg-slate-900/40 flex items-center justify-center p-4 z-10">
        <form class="card w-full max-w-md p-6 space-y-4" [formGroup]="form" (ngSubmit)="save()">
          <h2 class="font-semibold">{{ editing() ? 'Edit contact' : 'New contact' }}</h2>
          <div><label class="label">Full name</label><input class="input" formControlName="fullName" /></div>
          <div><label class="label">Email</label><input class="input" type="email" formControlName="email" /></div>
          <div><label class="label">Phone</label><input class="input" formControlName="phone" /></div>
          <div><label class="label">Company</label><input class="input" formControlName="companyName" /></div>
          @if (auth.isAdmin()) {
            <div>
              <label class="label">Assigned to</label>
              <select class="input" formControlName="assignedToUserId">
                @for (u of reps(); track u.id) { <option [ngValue]="u.id">{{ u.fullName }}</option> }
              </select>
            </div>
          }
          @if (error()) { <p class="error">{{ error() }}</p> }
          <div class="flex justify-end gap-2">
            <button type="button" class="btn-secondary" (click)="formOpen.set(false)">Cancel</button>
            <button class="btn-primary" [disabled]="form.invalid">Save</button>
          </div>
        </form>
      </div>
    }

    @if (activityFor(); as c) {
      <div class="fixed inset-0 bg-slate-900/40 flex items-center justify-center p-4 z-10">
        <div class="card w-full max-w-lg p-6 space-y-4">
          <h2 class="font-semibold">Activity · {{ c.fullName }}</h2>
          <p class="text-xs text-slate-500">Logging an activity marks this contact as contacted and clears the overdue flag.</p>
          <form class="flex gap-2" [formGroup]="noteForm" (ngSubmit)="logNote(c)">
            <input class="input" formControlName="note" placeholder="e.g. Called, left voicemail" />
            <button class="btn-primary" [disabled]="noteForm.invalid">Log</button>
          </form>
          @if (error()) { <p class="error">{{ error() }}</p> }
          <ul class="max-h-64 overflow-y-auto divide-y divide-slate-100">
            @for (n of notes(); track n.id) {
              <li class="py-2 text-sm"><p>{{ n.note }}</p><p class="text-xs text-slate-500">{{ n.authorName }} · {{ n.createdAt | date: 'medium' }}</p></li>
            } @empty { <li class="py-2 text-sm text-slate-500">No activity yet.</li> }
          </ul>
          <div class="flex justify-end"><button class="btn-secondary" (click)="activityFor.set(null)">Close</button></div>
        </div>
      </div>
    }
  `,
})
export class LeadsPage implements OnInit {
  private api = inject(ApiService);
  private fb = inject(FormBuilder);
  auth = inject(AuthService);

  contacts = signal<Contact[]>([]);
  reps = signal<User[]>([]);
  formOpen = signal(false);
  editing = signal<Contact | null>(null);
  activityFor = signal<Contact | null>(null);
  notes = signal<ActivityNote[]>([]);
  error = signal('');

  form = this.fb.group({
    fullName: ['', [Validators.required, Validators.maxLength(150)]],
    email: ['', Validators.email],
    phone: [''],
    companyName: [''],
    assignedToUserId: [null as number | null],
  });
  noteForm = this.fb.nonNullable.group({ note: ['', [Validators.required, Validators.maxLength(2000)]] });

  ngOnInit() {
    this.load();
    if (this.auth.isAdmin()) this.api.users().subscribe(u => this.reps.set(u.filter(x => x.isActive)));
  }

  load() { this.api.contacts().subscribe(c => this.contacts.set(c)); }

  openForm(c: Contact | null) {
    this.error.set('');
    this.editing.set(c);
    this.form.reset({
      fullName: c?.fullName ?? '', email: c?.email ?? '', phone: c?.phone ?? '',
      companyName: c?.companyName ?? '', assignedToUserId: c?.assignedToUserId ?? this.auth.user()?.id ?? null,
    });
    this.formOpen.set(true);
  }

  save() {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const body = { ...v, email: v.email || null, phone: v.phone || null, companyName: v.companyName || null };
    this.api.saveContact(this.editing()?.id ?? null, body as never).subscribe({
      next: () => { this.formOpen.set(false); this.load(); },
      error: e => this.error.set(errorMessage(e)),
    });
  }

  openActivity(c: Contact) {
    this.error.set('');
    this.noteForm.reset({ note: '' });
    this.activityFor.set(c);
    this.api.activities(c.id).subscribe(n => this.notes.set(n));
  }

  logNote(c: Contact) {
    if (this.noteForm.invalid) return;
    this.api.logActivity(c.id, this.noteForm.getRawValue().note).subscribe({
      next: () => { this.noteForm.reset({ note: '' }); this.api.activities(c.id).subscribe(n => this.notes.set(n)); this.load(); },
      error: e => this.error.set(errorMessage(e)),
    });
  }
}
