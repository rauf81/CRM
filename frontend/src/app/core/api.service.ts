import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import {
  ActivityNote, AuditLog, CompanySettings, Contact, ContactPage, Currency, Dashboard, Deal, ImportResult, Invoice, JobResult, LoginResponse, PipelineStage, ReminderLog, ReminderStatus, Role, User,
} from './models';

export const API_URL = '/api';   // same-origin; the dev server proxies it (see proxy.conf.json)

export interface InvoicePayload {
  dealId: number;
  dueDate: string | null;
  currencyCode?: string | null;   // set on create only; locked afterwards
  items: { description: string; quantity: number; unitPrice: number; isTaxExempt: boolean }[];
}

@Injectable({ providedIn: 'root' })
export class ApiService {
  private http = inject(HttpClient);

  login(email: string, password: string) { return this.http.post<LoginResponse>(`${API_URL}/auth/login`, { email, password }); }
  me() { return this.http.get<User>(`${API_URL}/auth/me`); }
  logout() { return this.http.post<void>(`${API_URL}/auth/logout`, {}); }

  users() { return this.http.get<User[]>(`${API_URL}/users`); }
  createUser(u: { fullName: string; email: string; password: string; role: Role }) {
    // Server expects the enum; it accepts the numeric value (Admin=1, SalesRep=2).
    return this.http.post<User>(`${API_URL}/users`, { ...u, role: u.role === 'Admin' ? 1 : 2 });
  }

  settings() { return this.http.get<CompanySettings>(`${API_URL}/settings`); }
  saveSettings(s: CompanySettings) { return this.http.put<CompanySettings>(`${API_URL}/settings`, s); }

  dashboard() { return this.http.get<Dashboard>(`${API_URL}/dashboard`); }

  contacts() { return this.http.get<Contact[]>(`${API_URL}/contacts`); }
  contactsPage(page: number, pageSize: number, search: string) {
    return this.http.get<ContactPage>(`${API_URL}/contacts/paged`, { params: { page, pageSize, search } });
  }
  auditLogs(p: { action?: string; entity?: string; userId?: number; from?: string; to?: string; beforeId?: number; take?: number }) {
    const params: Record<string, string | number> = {};
    for (const [k, v] of Object.entries(p)) if (v !== undefined && v !== null && v !== '') params[k] = v as string | number;
    return this.http.get<AuditLog[]>(`${API_URL}/audit-logs`, { params });
  }
  saveContact(id: number | null, c: Partial<Contact> & { assignedToUserId?: number | null }) {
    return id ? this.http.put<Contact>(`${API_URL}/contacts/${id}`, c) : this.http.post<Contact>(`${API_URL}/contacts`, c);
  }
  importContacts(file: File) {
    const body = new FormData();
    body.append('file', file, file.name);
    return this.http.post<ImportResult>(`${API_URL}/contacts/import`, body);
  }
  /** Downloads a server CSV (template or export) through the normal cookie + CSRF-header path. */
  downloadCsv(path: string, fileName: string) {
    this.http.get(`${API_URL}/${path}`, { responseType: 'blob' }).subscribe(b => ApiService.saveBlob(b, fileName));
  }
  exportCsv(resource: 'contacts' | 'deals' | 'invoices') {
    return this.http.get(`${API_URL}/export/${resource}`, { responseType: 'blob' });
  }
  static saveBlob(blob: Blob, fileName: string) {
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url; a.download = fileName; a.click();
    URL.revokeObjectURL(url);
  }
  activities(contactId: number) { return this.http.get<ActivityNote[]>(`${API_URL}/contacts/${contactId}/activities`); }
  logActivity(contactId: number, note: string, dealId: number | null = null) {
    return this.http.post<ActivityNote>(`${API_URL}/contacts/${contactId}/activities`, { note, dealId });
  }

  deals() { return this.http.get<Deal[]>(`${API_URL}/deals`); }
  createDeal(d: { title: string; value: number; contactId: number }) { return this.http.post<Deal>(`${API_URL}/deals`, d); }
  moveDeal(id: number, stageId: number, lossReason: string | null) {
    return this.http.post<Deal>(`${API_URL}/deals/${id}/stage`, { stageId, lossReason });
  }

  pipelineStages() { return this.http.get<PipelineStage[]>(`${API_URL}/pipeline-stages`); }
  addStage(name: string) { return this.http.post<PipelineStage>(`${API_URL}/pipeline-stages`, { name }); }
  renameStage(id: number, name: string) { return this.http.put<PipelineStage>(`${API_URL}/pipeline-stages/${id}`, { name }); }
  reorderStages(stageIds: number[]) { return this.http.put<PipelineStage[]>(`${API_URL}/pipeline-stages/order`, { stageIds }); }
  deleteStage(id: number) { return this.http.delete<void>(`${API_URL}/pipeline-stages/${id}`); }

  invoices() { return this.http.get<Invoice[]>(`${API_URL}/invoices`); }
  invoice(id: number) { return this.http.get<Invoice>(`${API_URL}/invoices/${id}`); }
  createInvoice(p: InvoicePayload) { return this.http.post<Invoice>(`${API_URL}/invoices`, p); }
  updateInvoice(id: number, p: InvoicePayload) { return this.http.put<Invoice>(`${API_URL}/invoices/${id}`, p); }
  payInvoice(id: number, paymentMethod: string, paidDate: string | null) {
    return this.http.post<Invoice>(`${API_URL}/invoices/${id}/pay`, { paymentMethod, paidDate });
  }
  voidInvoice(id: number, reason: string) { return this.http.post<Invoice>(`${API_URL}/invoices/${id}/void`, { reason }); }
  recordPayment(id: number, p: { amount: number; paymentDate: string | null; method: string; referenceNote: string | null }) {
    return this.http.post<Invoice>(`${API_URL}/invoices/${id}/payments`, p);
  }

  reminderStatus() { return this.http.get<ReminderStatus>(`${API_URL}/reminders/status`); }
  saveReminderSettings(emailEnabled: boolean, whatsAppEnabled: boolean) {
    return this.http.put<ReminderStatus>(`${API_URL}/reminders/settings`, { emailEnabled, whatsAppEnabled });
  }
  reminderLogs() { return this.http.get<ReminderLog[]>(`${API_URL}/reminders/logs`); }
  runReminderJob(job: 'lead-sla' | 'overdue-invoices') { return this.http.post<JobResult>(`${API_URL}/reminders/run/${job}`, {}); }

  currencies() { return this.http.get<Currency[]>(`${API_URL}/currencies`); }
  addCurrency(c: { code: string; symbol: string; exchangeRateToBase: number }) { return this.http.post<Currency>(`${API_URL}/currencies`, c); }
  updateCurrency(code: string, c: { symbol: string; exchangeRateToBase: number; isActive: boolean }) {
    return this.http.put<Currency>(`${API_URL}/currencies/${code}`, c);
  }
}
