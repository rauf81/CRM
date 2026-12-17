import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import {
  ActivityNote, CompanySettings, Contact, Dashboard, Deal, DealStage, Invoice, LoginResponse, Role, User,
} from './models';

export const API_URL = '/api';   // same-origin; the dev server proxies it (see proxy.conf.json)

export interface InvoicePayload {
  dealId: number;
  dueDate: string | null;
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
  saveContact(id: number | null, c: Partial<Contact> & { assignedToUserId?: number | null }) {
    return id ? this.http.put<Contact>(`${API_URL}/contacts/${id}`, c) : this.http.post<Contact>(`${API_URL}/contacts`, c);
  }
  activities(contactId: number) { return this.http.get<ActivityNote[]>(`${API_URL}/contacts/${contactId}/activities`); }
  logActivity(contactId: number, note: string, dealId: number | null = null) {
    return this.http.post<ActivityNote>(`${API_URL}/contacts/${contactId}/activities`, { note, dealId });
  }

  deals() { return this.http.get<Deal[]>(`${API_URL}/deals`); }
  createDeal(d: { title: string; value: number; contactId: number }) { return this.http.post<Deal>(`${API_URL}/deals`, d); }
  moveDeal(id: number, stage: DealStage, lossReason: string | null) {
    const n = { New: 1, Contacted: 2, ProposalSent: 3, Won: 4, Lost: 5 }[stage];
    return this.http.post<Deal>(`${API_URL}/deals/${id}/stage`, { stage: n, lossReason });
  }

  invoices() { return this.http.get<Invoice[]>(`${API_URL}/invoices`); }
  invoice(id: number) { return this.http.get<Invoice>(`${API_URL}/invoices/${id}`); }
  createInvoice(p: InvoicePayload) { return this.http.post<Invoice>(`${API_URL}/invoices`, p); }
  updateInvoice(id: number, p: InvoicePayload) { return this.http.put<Invoice>(`${API_URL}/invoices/${id}`, p); }
  payInvoice(id: number, paymentMethod: string, paidDate: string | null) {
    return this.http.post<Invoice>(`${API_URL}/invoices/${id}/pay`, { paymentMethod, paidDate });
  }
  voidInvoice(id: number, reason: string) { return this.http.post<Invoice>(`${API_URL}/invoices/${id}/void`, { reason }); }
}
