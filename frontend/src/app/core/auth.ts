import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { tap } from 'rxjs';
import { ApiService } from './api.service';
import { LoginResponse, User } from './models';

const TOKEN_KEY = 'crm_token';
const USER_KEY = 'crm_user';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private api = inject(ApiService);
  private router = inject(Router);

  readonly user = signal<User | null>(this.loadUser());
  readonly isLoggedIn = computed(() => !!this.user() && !!this.token);
  readonly isAdmin = computed(() => this.user()?.role === 'Admin');

  get token(): string | null { return localStorage.getItem(TOKEN_KEY); }

  login(email: string, password: string) {
    return this.api.login(email, password).pipe(tap((r: LoginResponse) => {
      localStorage.setItem(TOKEN_KEY, r.token);
      localStorage.setItem(USER_KEY, JSON.stringify(r.user));
      this.user.set(r.user);
    }));
  }

  logout() {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(USER_KEY);
    this.user.set(null);
    this.router.navigate(['/login']);
  }

  private loadUser(): User | null {
    try { return JSON.parse(localStorage.getItem(USER_KEY) ?? 'null'); } catch { return null; }
  }
}

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const token = auth.token;
  const authed = token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;
  return next(authed).pipe(
    tap({
      error: (e: unknown) => {
        // Expired/invalid token on a protected call -> back to login (not for the login call itself).
        if (e instanceof HttpErrorResponse && e.status === 401 && !req.url.endsWith('/auth/login')) auth.logout();
      },
    }),
  );
};

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isLoggedIn() ? true : inject(Router).parseUrl('/login');
};

export const adminGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isAdmin() ? true : inject(Router).parseUrl('/dashboard');
};

/** Pulls the API's { message } out of an error response. */
export function errorMessage(e: unknown, fallback = 'Something went wrong.'): string {
  if (e instanceof HttpErrorResponse) {
    if (e.error?.message) return e.error.message;
    if (e.error?.errors) return Object.values(e.error.errors as Record<string, string[]>).flat().join(' ');
    if (e.status === 403) return 'You do not have permission to do that.';
    if (e.status === 0) return 'Cannot reach the server.';
  }
  return fallback;
}
