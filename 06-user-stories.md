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

## UI & Themes

| ID | Story | Acceptance criteria (Done when...) | Depends on | Jira |
|---|---|---|---|---|
| US-09 | As a user, I want a clean, professional login page with the product logo whose layout matches my selected theme, so that the portal feels trustworthy and consistent when I sign in. | Done when the login page shows the Orbita logo, email, password and Sign in. Done when the layout follows the theme: Teal = centred card, Indigo = split screen, Rose = warm centred card, Midnight dark = minimal dark card. Done when the theme picker is on the login page. Done when invalid sign-in shows a clear error. Done when it works on desktop and mobile. | US-01, US-12 | CRM-12 |
| US-10 | As a user, I want a redesigned dashboard with a greeting, KPI cards and a pipeline-by-stage chart whose layout matches my selected theme, so that I see my sales status at a glance. | Done when the 4 KPIs show. Done when the pipeline chart counts deals per stage from live data. Done when the layout follows the theme (banner and bars, icon cards and segmented bar, hero figures, accent cards and column chart). Done when overdue leads and recent deals appear. Done when Sales Reps see only their own records. | US-03, US-04, US-08, US-12, D-02 | CRM-13 |
| US-11 | As a user, I want navigation that shows my name and role, so that I can move between pages and log out easily. | Done when the nav shows Dashboard, Leads, Deals and Invoices. Done when Team & Settings shows only for Admins. Done when the current page is highlighted. Done when light themes use a top bar and Midnight dark uses a left sidebar. Done when Log out ends the session. | US-01 | CRM-14 |
| US-12 | As a user, I want to choose between four themes at run time, each with its own colours and layout, so that the portal suits my preference. | Done when I can pick Teal light, Indigo light, Rose sunset or Midnight dark from the login page and the navigation. Done when the app recolours without a reload. Done when login, dashboard and navigation layouts change with the theme. Done when my choice is remembered in this browser. Done when text stays readable in every theme. | US-11 | CRM-15 |


## Phase 2 · User Stories & Acceptance Criteria

### Epic 1: Bulk CSV Import & Export
* **US-2.1 (CSV Contact Import):** As a Sales Rep or Admin, I want to upload a CSV file of contacts to add leads in bulk.
  * *AC:* Downloadable sample template; duplicates skipped; summary modal shows `Imported`, `Skipped`, and a download link for `errors.csv`.
* **US-2.2 (CSV Data Export):** As an Admin, I want to export Contacts, Deals, and Invoices to CSV respecting active filters.

### Epic 2: Automated Reminders (Email & WhatsApp)
* **US-2.3 (24-Hour Lead SLA Reminder):** As a Sales Rep, I want an automated Email/WhatsApp alert if my assigned lead stays in `New` for >24 hours.
  * *AC:* Runs hourly; fires once per overdue lead; logged in `reminder_logs`.
* **US-2.4 (Overdue Invoice Reminder):** As an Admin, I want automated Email/WhatsApp reminders sent to clients when an invoice passes its `due_date`.
  * *AC:* Triggers only for `Unpaid` or `Partially Paid` invoices (max 3 reminders, 3 days apart).

### Epic 3: Partial Payments & Multi-Currency
* **US-2.5 (Record Partial Payment):** As a Sales Rep or Admin, I want to log installment payments against an invoice.
  * *AC:* Blocks overpayment; auto-updates status to `Partially Paid` or `Paid`; displays installment ledger.
* **US-2.6 (Multi-Currency Invoicing):** As a Sales Rep, I want to issue invoices in foreign currencies (e.g., USD, AED, EUR) while Dashboard KPIs convert totals back to base currency.

### Epic 4: Custom Pipeline Builder & Audit Logs
* **US-2.7 (Custom Pipeline Stages):** As an Admin, I want to add, rename, reorder, and delete pipeline stages (`Won` and `Lost` locked).
* **US-2.8 (Admin Audit Logs):** As an Admin, I want a read-only audit log of record deletions, role updates, and settings/pipeline changes.
