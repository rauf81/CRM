export type Role = 'Admin' | 'SalesRep';
export type DealStage = 'New' | 'Contacted' | 'ProposalSent' | 'Won' | 'Lost';
export const STAGES: DealStage[] = ['New', 'Contacted', 'ProposalSent', 'Won', 'Lost'];
export const STAGE_LABEL: Record<DealStage, string> = {
  New: 'New', Contacted: 'Contacted', ProposalSent: 'Proposal Sent', Won: 'Won', Lost: 'Lost',
};
// Q9 (payment methods) is still open in 04-open-questions.md; these mirror the API defaults.
export const PAYMENT_METHODS = ['Cash', 'Bank Transfer', 'Credit Card', 'Cheque', 'Other'];

export interface User { id: number; fullName: string; email: string; role: Role; isActive: boolean; }
export interface LoginResponse { token: string; expiresAt: string; user: User; }

export interface CompanySettings { companyName: string; logoUrl: string | null; currency: string; defaultTaxRate: number; address: string | null; }

export interface Contact {
  id: number; fullName: string; email: string | null; phone: string | null; companyName: string | null;
  assignedToUserId: number; assignedToName: string; createdAt: string; lastContactedAt: string | null; isOverdue: boolean;
}
export interface ActivityNote { id: number; contactId: number; dealId: number | null; authorName: string; note: string; createdAt: string; }

export interface Deal {
  id: number; title: string; value: number; stage: DealStage; lossReason: string | null;
  contactId: number; contactName: string; assignedToUserId: number; assignedToName: string; createdAt: string; updatedAt: string;
}

export interface InvoiceItem { id: number; description: string; quantity: number; unitPrice: number; isTaxExempt: boolean; lineTotal: number; }
export type InvoiceStatus = 'Unpaid' | 'Paid' | 'Void';
export interface Invoice {
  id: number; invoiceNumber: string; status: InvoiceStatus; dealId: number; dealTitle: string;
  contactId: number; contactName: string; createdByName: string;
  taxRate: number; subtotal: number; taxAmount: number; total: number; currency: string;
  issueDate: string; dueDate: string | null; paidDate: string | null; paymentMethod: string | null; voidReason: string | null;
  isLocked: boolean; items: InvoiceItem[];
}

export interface Dashboard {
  totalLeads: number; activeDealsValue: number; paidRevenue: number; unpaidInvoices: number;
  overdueLeads: Contact[]; recentDeals: Deal[];
}
