import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { AuthService, errorMessage } from '../core/auth';
import { ActivityNote, Contact, ImportResult, User } from '../core/models';

@Component({
  selector: 'app-leads',
  imports: [DatePipe, FormsModule, ReactiveFormsModule],
  template: `
    <div class="flex items-center justify-between mb-6">
      <h1 class="text-2xl font-semibold">Leads &amp; Contacts</h1>
      <div class="flex gap-2">
        @if (auth.isAdmin()) { <button class="btn-secondary" (click)="exportCsv()">Export CSV</button> }
        <button class="btn-secondary" (click)="openImport()">Import CSV</button>
        <button class="btn-primary" (click)="openForm(null)">+ New contact</button>
      </div>
    </div>
    @if (error() && !formOpen() && !importOpen() && !activityFor()) { <p class="error mb-3">{{ error() }}</p> }

    <div class="flex flex-wrap items-center gap-3 mb-3">
      <input class="input max-w-xs" name="search" placeholder="Search name, email, phone, company" [ngModel]="search()" (ngModelChange)="onSearch($event)" />
      <span class="text-sm text-slate-500">{{ rangeText() }}</span>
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
          } @empty { <tr><td class="td text-slate-500" colspan="6">{{ search() ? 'No contacts match your search.' : 'No contacts yet.' }}</td></tr> }
        </tbody>
      </table>
    </div>
    <div class="flex items-center gap-2 mt-3">
      <button class="btn-secondary" [disabled]="page() <= 1" (click)="goTo(page() - 1)">Previous</button>
      <span class="text-sm text-slate-500">Page {{ page() }} of {{ pages() }}</span>
      <button class="btn-secondary" [disabled]="page() >= pages()" (click)="goTo(page() + 1)">Next</button>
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

    @if (importOpen()) {
      <div class="fixed inset-0 bg-slate-900/40 flex items-center justify-center p-4 z-10">
        <div class="card w-full max-w-md p-6 space-y-4">
          <h2 class="font-semibold">Import contacts from CSV</h2>
          @if (!result()) {
            <p class="text-xs text-slate-500">
              Columns: full_name (required), email, phone, company_name. Up to 1,000 rows and 2 MB. Rows with a duplicate email or phone,
              or invalid data, are skipped and listed in a report. Imported contacts are assigned to you.
              <a href="#" class="text-primary underline" (click)="$event.preventDefault(); downloadTemplate()">Download sample template</a>
            </p>
            <label class="block border-2 border-dashed rounded-xl p-6 text-center text-sm cursor-pointer"
                   [class]="dragging() ? 'border-primary bg-primary-50' : 'border-slate-300'"
                   (dragover)="$event.preventDefault(); dragging.set(true)" (dragleave)="dragging.set(false)" (drop)="onDrop($event)">
              @if (file(); as f) { <span class="font-medium">{{ f.name }}</span> <span class="text-slate-500">({{ (f.size / 1024).toFixed(1) }} KB)</span> }
              @else { Drag a .csv file here, or click to choose }
              <input type="file" accept=".csv,text/csv" class="hidden" (change)="onPick($event)" />
            </label>
            @if (error()) { <p class="error">{{ error() }}</p> }
            <div class="flex justify-end gap-2">
              <button class="btn-secondary" (click)="importOpen.set(false)">Cancel</button>
              <button class="btn-primary" [disabled]="!file() || uploading()" (click)="upload()">{{ uploading() ? 'Importing…' : 'Import' }}</button>
            </div>
          } @else {
            <div class="grid grid-cols-2 gap-3 text-center">
              <div class="rounded-lg bg-emerald-50 p-3"><p class="text-2xl font-semibold text-success">{{ result()!.imported }}</p><p class="text-xs text-slate-500">Imported</p></div>
              <div class="rounded-lg bg-amber-50 p-3"><p class="text-2xl font-semibold text-amber-700">{{ result()!.skipped }}</p><p class="text-xs text-slate-500">Skipped</p></div>
            </div>
            @if (result()!.errorsCsv) { <button class="btn-secondary w-full" (click)="downloadErrors()">Download errors.csv</button> }
            <div class="flex justify-end"><button class="btn-primary" (click)="importOpen.set(false)">Done</button></div>
          }
        </div>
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
  page = signal(1);
  total = signal(0);
  search = signal('');
  readonly pageSize = 50;
  pages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize)));
  rangeText = computed(() => {
    const t = this.total();
    if (!t) return '';
    const from = (this.page() - 1) * this.pageSize + 1;
    return `Showing ${from}–${Math.min(t, from + this.pageSize - 1)} of ${t}`;
  });
  private searchTimer: ReturnType<typeof setTimeout> | undefined;
  reps = signal<User[]>([]);
  formOpen = signal(false);
  editing = signal<Contact | null>(null);
  activityFor = signal<Contact | null>(null);
  notes = signal<ActivityNote[]>([]);
  error = signal('');
  importOpen = signal(false);
  dragging = signal(false);
  uploading = signal(false);
  file = signal<File | null>(null);
  result = signal<ImportResult | null>(null);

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

  load() {
    this.api.contactsPage(this.page(), this.pageSize, this.search()).subscribe({
      next: r => {
        this.total.set(r.total);
        if (r.items.length === 0 && r.total > 0 && this.page() > 1) { this.page.set(this.pages()); this.load(); return; }
        this.contacts.set(r.items);
      },
      error: e => this.error.set(errorMessage(e)),
    });
  }

  goTo(p: number) { this.page.set(Math.min(Math.max(1, p), this.pages())); this.load(); }

  onSearch(v: string) {
    this.search.set(v);
    clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => { this.page.set(1); this.load(); }, 300);
  }

  exportCsv() {
    this.error.set('');
    this.api.exportCsv('contacts').subscribe({
      next: b => ApiService.saveBlob(b, `contacts-${new Date().toISOString().substring(0, 10)}.csv`),
      error: e => this.error.set(errorMessage(e)),
    });
  }

  openImport() { this.error.set(''); this.file.set(null); this.result.set(null); this.importOpen.set(true); }
  downloadTemplate() { this.api.downloadCsv('contacts/csv-template', 'contacts-template.csv'); }

  private setFile(f: File | undefined) {
    this.error.set('');
    if (!f) return;
    if (!f.name.toLowerCase().endsWith('.csv')) { this.error.set('Only .csv files are accepted.'); return; }
    if (f.size > 2 * 1024 * 1024) { this.error.set('The file is larger than 2 MB.'); return; }
    this.file.set(f);
  }
  onPick(e: Event) { this.setFile((e.target as HTMLInputElement).files?.[0]); }
  onDrop(e: DragEvent) { e.preventDefault(); this.dragging.set(false); this.setFile(e.dataTransfer?.files?.[0]); }

  upload() {
    const f = this.file();
    if (!f) return;
    this.uploading.set(true); this.error.set('');
    this.api.importContacts(f).subscribe({
      next: r => { this.uploading.set(false); this.result.set(r); this.load(); },
      error: e => { this.uploading.set(false); this.error.set(errorMessage(e)); },
    });
  }

  downloadErrors() {
    const csv = this.result()?.errorsCsv;
    if (csv) ApiService.saveBlob(new Blob(['\uFEFF' + csv], { type: 'text/csv' }), 'errors.csv');
  }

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
