import { NgTemplateOutlet } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService, errorMessage } from '../core/auth';
import { ThemeService } from '../core/theme';
import { Logo } from '../layout/logo';
import { ThemePicker } from '../layout/theme-picker';

/** One login page, four layouts: teal = centred on colour, indigo = split screen, rose = warm centred, dark = minimal glow. */
@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, NgTemplateOutlet, Logo, ThemePicker],
  template: `
    <form [formGroup]="form" (ngSubmit)="submit()">
    <ng-template #fields>
      <div>
        <label class="label" for="email">Email</label>
        <input id="email" class="input" type="email" formControlName="email" autocomplete="username" placeholder="name@company.com" />
      </div>
      <div>
        <label class="label" for="pw">Password</label>
        <input id="pw" class="input" type="password" formControlName="password" autocomplete="current-password" />
      </div>
      @if (error()) { <p class="error">{{ error() }}</p> }
      <button class="btn-primary w-full py-2.5" [disabled]="form.invalid || busy()">{{ busy() ? 'Signing in…' : 'Sign in' }}</button>
    </ng-template>

    @switch (theme.current()) {

      @case ('indigo') {
        <div class="min-h-screen grid lg:grid-cols-2">
          <div class="hidden lg:flex flex-col justify-between bg-primary text-white p-12">
            <div class="flex items-center gap-3"><app-logo [size]="40" bg="#FFFFFF" fg="#4F46E5" /><span class="text-xl font-semibold">Orbita</span></div>
            <div>
              <h2 class="text-4xl font-semibold leading-tight">Every lead, deal and invoice in one place.</h2>
              <ul class="mt-8 space-y-3 text-primary-100">
                <li class="flex items-center gap-3"><span class="h-2 w-2 rounded-full bg-amber-400"></span>Follow up with leads before they go cold</li>
                <li class="flex items-center gap-3"><span class="h-2 w-2 rounded-full bg-amber-400"></span>Move deals through a clear pipeline</li>
                <li class="flex items-center gap-3"><span class="h-2 w-2 rounded-full bg-amber-400"></span>Invoice customers and get paid on time</li>
              </ul>
            </div>
            <p class="text-sm text-primary-100">CRM Portal · Phase 1</p>
          </div>
          <div class="relative flex items-center justify-center p-6 bg-white">
            <div class="absolute right-5 top-5"><app-theme-picker /></div>
            <div class="w-full max-w-sm space-y-5">
              <div class="lg:hidden flex items-center gap-2.5"><app-logo [size]="34" /><span class="text-lg font-semibold">Orbita</span></div>
              <div><h1 class="text-3xl font-semibold">Welcome back</h1><p class="text-sm text-slate-500 mt-1">Sign in to your account</p></div>
              <ng-container *ngTemplateOutlet="fields" />
            </div>
          </div>
        </div>
      }

      @case ('rose') {
        <div class="relative min-h-screen overflow-hidden flex items-center justify-center p-4">
          <div class="absolute -top-32 left-1/2 -translate-x-1/2 h-96 w-[48rem] rounded-b-[50%] bg-primary-50"></div>
          <div class="absolute right-6 top-6"><app-theme-picker /></div>
          <div class="relative w-full max-w-md">
            <div class="flex flex-col items-center mb-6">
              <app-logo [size]="56" />
              <h1 class="mt-4 text-3xl font-semibold">Hello again</h1>
              <p class="text-slate-500 text-sm mt-1">Sign in to continue to Orbita</p>
            </div>
            <div class="card p-8 space-y-5 rounded-[2rem] border-t-4 border-t-primary shadow-xl">
              <ng-container *ngTemplateOutlet="fields" />
            </div>
          </div>
        </div>
      }

      @case ('dark') {
        <div class="relative min-h-screen overflow-hidden flex items-center justify-center p-4">
          <div class="absolute left-1/2 top-1/3 -translate-x-1/2 -translate-y-1/2 h-96 w-96 rounded-full bg-primary opacity-20 blur-3xl"></div>
          <div class="absolute right-5 top-5"><app-theme-picker /></div>
          <div class="relative card w-full max-w-sm p-8 space-y-5 border-slate-300">
            <div class="flex items-center gap-3"><app-logo [size]="40" /><div><p class="font-semibold leading-tight">Orbita</p><p class="text-xs text-slate-500">CRM Portal</p></div></div>
            <div><h1 class="text-xl font-semibold">Sign in</h1><p class="text-sm text-slate-500">Use your work email</p></div>
            <ng-container *ngTemplateOutlet="fields" />
          </div>
        </div>
      }

      @default {
        <div class="relative min-h-screen overflow-hidden bg-primary flex items-center justify-center p-4">
          <div class="absolute -left-20 -top-20 h-72 w-72 rounded-full bg-primary-light"></div>
          <div class="absolute -right-16 -bottom-24 h-80 w-80 rounded-full bg-primary-dark"></div>
          <div class="absolute right-24 top-16 h-5 w-5 rounded-full bg-amber-400"></div>
          <div class="absolute right-5 top-5 rounded-full bg-white px-3 py-1.5"><app-theme-picker /></div>
          <div class="relative card w-full max-w-sm p-8 space-y-5 rounded-3xl">
            <div class="flex items-center gap-2.5"><app-logo [size]="36" /><span class="text-lg font-semibold">Orbita</span></div>
            <div><h1 class="text-2xl font-semibold">Sign in</h1><p class="text-sm text-slate-500 mt-1">Manage leads, deals and invoices</p></div>
            <ng-container *ngTemplateOutlet="fields" />
          </div>
        </div>
      }
    }
    </form>
  `,
})
export class LoginPage {
  private fb = inject(FormBuilder);
  private auth = inject(AuthService);
  private router = inject(Router);
  theme = inject(ThemeService);

  form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });
  busy = signal(false);
  error = signal('');

  submit() {
    if (this.form.invalid) return;
    this.busy.set(true);
    this.error.set('');
    const { email, password } = this.form.getRawValue();
    this.auth.login(email, password).subscribe({
      next: () => this.router.navigate(['/dashboard']),
      error: (e) => { this.error.set(errorMessage(e, 'Sign-in failed.')); this.busy.set(false); },
    });
  }
}
