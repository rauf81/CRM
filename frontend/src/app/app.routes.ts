import { Routes } from '@angular/router';
import { adminGuard, authGuard } from './core/auth';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./pages/login').then(m => m.LoginPage) },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./layout/shell').then(m => m.Shell),
    children: [
      { path: 'dashboard', loadComponent: () => import('./pages/dashboard').then(m => m.DashboardPage) },
      { path: 'leads', loadComponent: () => import('./pages/leads').then(m => m.LeadsPage) },
      { path: 'deals', loadComponent: () => import('./pages/deals').then(m => m.DealsPage) },
      { path: 'invoices', loadComponent: () => import('./pages/invoices').then(m => m.InvoicesPage) },
      { path: 'invoices/new', loadComponent: () => import('./pages/invoice-form').then(m => m.InvoiceFormPage) },
      { path: 'invoices/:id/edit', loadComponent: () => import('./pages/invoice-form').then(m => m.InvoiceFormPage) },
      { path: 'invoices/:id', loadComponent: () => import('./pages/invoice-detail').then(m => m.InvoiceDetailPage) },
      { path: 'team', canActivate: [adminGuard], loadComponent: () => import('./pages/team').then(m => m.TeamPage) },
      { path: 'settings/pipeline', canActivate: [adminGuard], loadComponent: () => import('./pages/pipeline').then(m => m.PipelinePage) },
      { path: 'settings/audit-logs', canActivate: [adminGuard], loadComponent: () => import('./pages/audit-logs').then(m => m.AuditLogsPage) },
      { path: 'settings/automation', canActivate: [adminGuard], loadComponent: () => import('./pages/currencies').then(m => m.CurrenciesPage) },
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
    ],
  },
  { path: '**', redirectTo: '' },
];
