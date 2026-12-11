import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService, errorMessage } from '../core/auth';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule],
  template: `
    <div class="min-h-screen flex items-center justify-center p-4">
      <form class="card w-full max-w-sm p-8 space-y-5" [formGroup]="form" (ngSubmit)="submit()">
        <div class="text-center">
          <div class="mx-auto h-12 w-12 rounded-xl bg-primary text-white flex items-center justify-center text-xl font-bold">C</div>
          <h1 class="mt-4 text-xl font-semibold">Sign in to CRM Portal</h1>
        </div>
        <div>
          <label class="label" for="email">Email</label>
          <input id="email" class="input" type="email" formControlName="email" autocomplete="username" />
        </div>
        <div>
          <label class="label" for="pw">Password</label>
          <input id="pw" class="input" type="password" formControlName="password" autocomplete="current-password" />
        </div>
        @if (error()) { <p class="error">{{ error() }}</p> }
        <button class="btn-primary w-full" [disabled]="form.invalid || busy()">{{ busy() ? 'Signing in…' : 'Sign in' }}</button>
      </form>
    </div>
  `,
})
export class LoginPage {
  private fb = inject(FormBuilder);
  private auth = inject(AuthService);
  private router = inject(Router);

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
