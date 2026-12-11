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