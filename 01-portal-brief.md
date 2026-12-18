# 01 · Portal Brief: Custom CRM Portal

> **Note:** This is the starting project brief for Phase 1 (Core MVP). Keep the scope limited to what is listed below.

## Who it's for
Internal **Sales Representatives** who manage customer leads and deals, and **System Admins** who handle initial setup, user access, and billing oversight.

## The problem
Today customer data, call notes, and invoices are scattered across Excel sheets, WhatsApp, and emails. Leads are forgotten, duplicate contacts are created, and management has no real-time visibility into pending invoices or closed deals.

## What a good result looks like
* Users can securely log in based on their role (`Admin` or `Sales Rep`).
* Admins can configure company settings (currency, tax rate, logo) and create user accounts.
* Sales Reps can add contacts, move deals through fixed pipeline stages (`New`, `Contacted`, `Proposal Sent`, `Won`, `Lost`), and create itemized invoices.
* Payments can be marked as `Paid` or `Unpaid`, and a dashboard shows key KPIs.
* All new leads should be contacted within 24 hours.

## Out of scope (for now)
* Bulk CSV import/export
* Automated WhatsApp or email reminders
* Partial payments and multi-currency conversion
* Custom pipeline stage builder

## Notes
* Sales Reps follow up on leads whenever they get time between meetings.
* Only Admins can delete records.

# 01 · Portal Brief: Custom CRM Portal (Phase 2 - Growth & Automation)
> **Note:** This is the Phase 2 project brief building on top of Phase 1 (Core MVP). All existing Phase 1 data, roles, and workflows must remain intact and backward-compatible.

## Who it's for
* **Sales Representatives:** Who need faster bulk data entry, automated follow-up alerts, and flexible installment/multi-currency billing for clients.
* **System Admins & Management:** Who need custom sales pipeline stages, multi-currency exchange rate controls, bulk data exports, and an audit trail of critical actions.

## The problem
While Phase 1 centralized contacts, deals, and basic invoicing, manual processes still slow down daily operations as volume grows. Sales Reps have to enter contacts one by one, manually watch the clock for 24-hour lead follow-ups, and cannot record partial/installment payments or foreign currency deals. Meanwhile, Admins lack the ability to customize pipeline stages or track who deleted or altered key records.

## What a good result looks like
* **Bulk CSV Import & Export:** Users can bulk-import contacts via CSV (with automatic duplicate phone/email detection and a downloadable error report) and export Contacts, Deals, and Invoices to CSV.
* **Automated Reminders (Email & WhatsApp):** Automated notifications trigger for Sales Reps when a `New` lead goes uncontacted for >24 hours, and for clients when an invoice becomes overdue.
* **Partial Payments & Multi-Currency:** Invoices support installment payments (auto-updating status across `Unpaid`, `Partially Paid`, and `Paid`) and multiple currencies with Admin-configured exchange rates locked per invoice.
* **Custom Pipeline Stage Builder:** Admins can add, rename, reorder, and delete pipeline stages to fit their sales workflow (while `Won` and `Lost` remain locked final states).
* **Admin Audit Logs:** Admins can view a tamper-proof history of critical actions (record deletions, role changes, and pipeline/settings updates).

## Out of scope (for Phase 2)
* AI lead scoring or predictive sales forecasting
* Two-way live WhatsApp or Email chat inbox inside the CRM
* Native iOS/Android mobile apps
* Third-party accounting software sync (e.g., QuickBooks, Xero)

## Notes & Constraints
* **Backward Compatibility:** Existing Phase 1 deals and invoices must migrate cleanly without losing historical values.
* **Strict Permissions:** Only Admins can manage custom pipeline stages, configure currencies/exchange rates, delete records, and view Audit Logs.
* **Anti-Spam Rule:** Automated reminders must log every sent alert so the same lead or overdue invoice never triggers duplicate spam.
