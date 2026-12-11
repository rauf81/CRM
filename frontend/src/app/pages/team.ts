import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { errorMessage } from '../core/auth';
import { Role, User } from '../core/models';

/** US-01 (user accounts + roles) and US-02 (company settings). Admin only. */
@Component({
  selector: 'app-team',
  imports: [ReactiveFormsModule],
  template: `
    <h1 class="text-2xl font-semibold mb-6">Team &amp; Settings</h1>
    <div class="grid gap-6 lg:grid-cols-2">
      <section class="card p-6 space-y-4">
        <h2 class="font-semibold">Company settings</h2>
        <form class="space-y-4" [formGroup]="settingsForm" (ngSubmit)="saveSettings()">
          <div><label class="label">Company name</label><input class="input" formControlName="companyName" /></div>
          <div class="grid grid-cols-2 gap-4">
            <div><label class="label">Currency (ISO code)</label><input class="input uppercase" maxlength="3" formControlName="currency" /></div>
            <div><label class="label">Default tax rate (%)</label><input class="input" type="number" min="0" max="100" step="0.01" formControlName="defaultTaxRate" /></div>
          </div>
          <div><label class="label">Logo URL</label><input class="input" formControlName="logoUrl" /></div>
          <div><label class="label">Address</label><textarea class="input" rows="2" formControlName="address"></textarea></div>
          @if (settingsMsg()) { <p class="text-sm" [class]="settingsOk() ? 'text-success' : 'text-danger'">{{ settingsMsg() }}</p> }
          <button class="btn-primary" [disabled]="settingsForm.invalid">Save settings</button>
        </form>
      </section>

      <section class="card p-6 space-y-4">
        <h2 class="font-semibold">Users</h2>
        <ul class="divide-y divide-slate-100">
          @for (u of users(); track u.id) {
            <li class="py-2 flex items-center justify-between text-sm">
              <span><span class="font-medium">{{ u.fullName }}</span> <span class="text-slate-400">{{ u.email }}</span></span>
              <span class="badge" [class]="u.role === 'Admin' ? 'bg-indigo-100 text-indigo-700' : 'bg-slate-100 text-slate-700'">{{ u.role === 'Admin' ? 'Admin' : 'Sales Rep' }}</span>
            </li>
          }
        </ul>
        <form class="space-y-3 border-t border-slate-200 pt-4" [formGroup]="userForm" (ngSubmit)="createUser()">
          <h3 class="text-sm font-semibold">Add user</h3>
          <input class="input" placeholder="Full name" formControlName="fullName" />
          <input class="input" type="email" placeholder="Email" formControlName="email" />
          <input class="input" type="password" placeholder="Password (min 8 characters)" formControlName="password" autocomplete="new-password" />
          <select class="input" formControlName="role">
            <option value="SalesRep">Sales Rep</option><option value="Admin">Admin</option>
          </select>
          @if (userError()) { <p class="error">{{ userError() }}</p> }
          <button class="btn-primary" [disabled]="userForm.invalid">Create user</button>
        </form>
      </section>
    </div>
  `,
})
export class TeamPage implements OnInit {
  private api = inject(ApiService);
  private fb = inject(FormBuilder);

  users = signal<User[]>([]);
  userError = signal('');
  settingsMsg = signal('');
  settingsOk = signal(true);

  settingsForm = this.fb.group({
    companyName: ['', [Validators.required, Validators.maxLength(200)]],
    currency: ['USD', [Validators.required, Validators.minLength(3), Validators.maxLength(3)]],
    defaultTaxRate: [0, [Validators.required, Validators.min(0), Validators.max(100)]],
    logoUrl: [''],
    address: [''],
  });
  userForm = this.fb.nonNullable.group({
    fullName: ['', Validators.required],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
    role: ['SalesRep' as Role, Validators.required],
  });

  ngOnInit() {
    this.api.users().subscribe(u => this.users.set(u));
    this.api.settings().subscribe(s => this.settingsForm.patchValue({ ...s, logoUrl: s.logoUrl ?? '', address: s.address ?? '' }));
  }

  saveSettings() {
    if (this.settingsForm.invalid) return;
    const v = this.settingsForm.getRawValue();
    this.api.saveSettings({
      companyName: v.companyName!, currency: v.currency!, defaultTaxRate: Number(v.defaultTaxRate),
      logoUrl: v.logoUrl || null, address: v.address || null,
    }).subscribe({
      next: () => { this.settingsOk.set(true); this.settingsMsg.set('Settings saved.'); },
      error: e => { this.settingsOk.set(false); this.settingsMsg.set(errorMessage(e)); },
    });
  }

  createUser() {
    if (this.userForm.invalid) return;
    this.userError.set('');
    this.api.createUser(this.userForm.getRawValue()).subscribe({
      next: () => { this.userForm.reset({ fullName: '', email: '', password: '', role: 'SalesRep' }); this.api.users().subscribe(u => this.users.set(u)); },
      error: e => this.userError.set(errorMessage(e)),
    });
  }
}
