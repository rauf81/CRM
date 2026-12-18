export type Role = 'Admin' | 'SalesRep';
export interface PipelineStage { id: number; name: string; orderIndex: number; isSystemLocked: boolean; dealCount: number; }
// Q9 (payment methods) is still open in 04-open-questions.md; these mirror the API defaults.
export const PAYMENT_METHODS = ['Cash', 'Bank Transfer', 'Credit Card', 'Cheque', 'Other'];

export interface User { id: number; fullName: string; email: string; role: Role; isActive: boolean; }
export interface LoginResponse { expiresAt: string; user: User; }

export interface CompanySettings { companyName: string; logoUrl: string | null; currency: string; defaultTaxRate: number; address: string | null; }

export interface Contact {
  id: number; fullName: string; email: string | null; phone: string | null; companyName: string | null;
  assignedToUserId: number; assignedToName: string; createdAt: string; lastContactedAt: string | null; isOverdue: boolean;
}
export interface ContactPage { items: Contact[]; total: number; page: number; pageSize: number; }
export interface AuditLog {
  id: number; createdAt: string; userId: number | null; action: string; entity: string | null; entityId: number | null;
  details: string | null; ipAddress: string | null; metadataJson: string | null; userName: string | null;
}
export interface ActivityNote { id: number; contactId: number; dealId: number | null; authorName: string; note: string; createdAt: string; }

export interface Deal {
  id: number; title: string; value: number; stage: string; stageId: number; lossReason: string | null;
  contactId: number; contactName: string; assignedToUserId: number; assignedToName: string; createdAt: string; updatedAt: string;
}

export interface InvoiceItem { id: number; description: string; quantity: number; unitPrice: number; isTaxExempt: boolean; lineTotal: number; }
export type InvoiceStatus = 'Unpaid' | 'PartiallyPaid' | 'Paid' | 'Void';
export interface Payment { id: number; amount: number; paymentDate: string; method: string | null; referenceNote: string | null; recordedByName: string; createdAt: string; }
export interface ImportResult { imported: number; skipped: number; errorsCsv: string | null; }
export interface ReminderStatus { liveMode: boolean; emailEnabled: boolean; whatsAppEnabled: boolean; }
export interface ReminderLog { id: number; entityType: string; entityId: number; channel: string; recipient: string; status: string; sentAt: string; }
export interface JobResult { checked: number; sent: number; skipped: number; }
export interface Currency { code: string; symbol: string; exchangeRateToBase: number; isActive: boolean; isBase: boolean; }
export interface Invoice {
  id: number; invoiceNumber: string; status: InvoiceStatus; dealId: number; dealTitle: string;
  contactId: number; contactName: string; createdByName: string;
  taxRate: number; subtotal: number; taxAmount: number; total: number; currency: string;
  issueDate: string; dueDate: string | null; paidDate: string | null; paymentMethod: string | null; voidReason: string | null;
  isLocked: boolean; items: InvoiceItem[];
  amountPaid: number; balanceDue: number; lockedExchangeRate: number; baseCurrency: string; payments: Payment[];
}

export interface Dashboard {
  totalLeads: number; activeDealsValue: number; paidRevenue: number; unpaidInvoices: number; pendingBalance: number; baseCurrency: string;
  overdueLeads: Contact[]; recentDeals: Deal[];
}
