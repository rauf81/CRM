# 06 · User Stories

> **Note:** Final approved user stories for Phase 1 (Core CRM MVP). Leave the Jira column empty until issues are created.

## Login & Setup

| ID | Story | Acceptance criteria (Done when...) | Depends on | Jira |
|---|---|---|---|---|
| US-01 | As an Admin, I want to log in and create user accounts with specific roles (Admin or Sales Rep), so that my team has secure access. | Done when users can log in with email/password. Done when Admins can assign roles during user creation. | none | CRM-4 |
| US-02 | As an Admin, I want to configure company details, default currency, and default tax rate, so that all invoices reflect our business settings. | Done when company profile and tax rate save properly. Done when new invoices pull these defaults automatically. | D-04 | CRM-5 |

## Leads & Deals

| ID | Story | Acceptance criteria (Done when...) | Depends on | Jira |
|---|---|---|---|---|
| US-03 | As a Sales Rep, I want to view only the contacts and deals assigned to me, so that my workspace stays focused and private. | Done when I see only my assigned records. Done when I cannot view another rep's leads or deals. | D-02 | CRM-6 |
| US-04 | As a Sales Rep, I want new leads uncontacted for over 24 working hours to be highlighted in red, so that I follow up before they go cold. | Done when leads older than 24 working hours show a red indicator. Done when logging a contact activity clears the flag. | D-01 | CRM-7 |
| US-05 | As a Sales Rep, I want to move deals across fixed pipeline stages and enter a reason when marking a deal Lost, so that our sales tracking is accurate. | Done when deals move across all 5 stages. Done when saving a "Lost" stage is blocked without a loss reason. | D-05 | CRM-8 |

## Transactions & Billing

| ID | Story | Acceptance criteria (Done when...) | Depends on | Jira |
|---|---|---|---|---|
| US-06 | As a Sales Rep, I want to create an itemized invoice linked to a deal with automatic tax calculation, so that I can bill customers accurately. | Done when line items calculate subtotal + default tax. Done when individual items can be marked tax-exempt. | D-04 | CRM-9 |
| US-07 | As a Sales Rep, I want to mark an invoice as Paid with the payment date and method, so that collected revenue is recorded. | Done when status updates to Paid and locks the invoice from further edits by Sales Reps. | D-03 | CRM-10 |
| US-08 | As an Admin, I want to view dashboard KPIs (Total Leads, Active Deals Value, Paid Revenue, Unpaid Invoices) and void locked invoices if needed, so that I have full financial control. | Done when all 4 KPI cards show real-time totals. Done when only Admins can void a Paid invoice. | D-03 | CRM-11 |