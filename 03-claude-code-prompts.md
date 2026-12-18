# 03 · Prompts for Claude Code

Use these in **Claude Code**, opened **inside this lab folder only**.
Claude Code is used today **only to save your plan into the `.md` files.** No software is built.
Every prompt is complete and ready to paste. If your group's answers differ, change only the table rows.

> **Rule:** Claude Code shows you each change before it saves. Read the change, then approve it. If it wants to touch a file not named in the prompt, say **no**.

---

## Step 0 · Setup (2 min)

1. Open a terminal in this `class2-lab` folder.
2. Type `claude` and press Enter.
3. Send:

**Prompt 0.1: Confirm the rules**

```text
Read CLAUDE.md and README.md in this folder.
In 5 bullet points, tell me the rules you will follow in this lab.
Do not change any files.
```

---

## After Step 1 · Save the questions

**Prompt 1.1: Save questions**

```text
Update 04-open-questions.md only.
Replace the empty questions table with the table below, and fill the "Gaps, assumptions and conflicts" list from the notes below.
Keep the file's heading and the note at the top. Show me the change before saving.

| # | Question | Why it matters | Blocking | Status |
|---|---|---|---|---|
| 1 | Is "contacted within 24 hours" a hard rule or a target? | The brief contradicts itself on follow-up time | Yes | Open |
| 2 | Who sees which customer records? | Data privacy and lead ownership between reps | Yes | Open |
| 3 | Can a Sales Rep edit an invoice after it is marked Paid? | Prevents unauthorized changes to financial records | Yes | Open |
| 4 | How are tax rates applied to invoices? | Ensures accurate billing and tax compliance | Yes | Open |
| 5 | What happens when a deal is marked "Lost"? | Management needs to know why deals are failing | Yes | Open |
| 6 | Can a Sales Rep create their own leads, or does Admin assign them? | Decides lead entry permissions and workflow | Yes | Open |
| 7 | Does Phase 1 need downloadable PDF invoices or just printable view? | Affects invoice document formatting scope | No | Open |
| 8 | What happens if duplicate contacts are entered? | Duplicate records are one of today's main problems | No | Open |
| 9 | Which payment methods should be listed in Phase 1? | Standardizes payment tracking (Cash, Bank Transfer, etc.) | No | Open |
| 10 | What exact KPIs should appear on the main dashboard? | "Key KPIs" is not explicitly defined in the brief | No | Open |

Notes:
- Gaps: no duplicate contact rules, no invoice lock policy, no loss-reason requirement, dashboard KPIs not listed
- Assumptions: only Admins can delete records; pipeline stages are fixed in Phase 1
- Conflicts: "new leads contacted within 24 hours" vs "sales reps follow up whenever they get time between meetings"
```

---

## After Step 2 · Save the decisions

**Prompt 2.1: Save decisions**

```text
Update 05-decisions-log.md only, then 04-open-questions.md.
1. Add the decisions below to the Decisions table, and the two items under "Still unclear".
2. In 04-open-questions.md, change Status for questions 1 to 5 to "Answered - see D-01" to "D-05", and questions 6 and 7 to "Still unclear".
Show me both changes before saving.

| ID | Question | Decision | Reason | Owner | Date |
|---|---|---|---|---|---|
| D-01 | Is 24 hours a hard rule or a target? | Target of 24 working hours. Uncontacted leads waiting longer are highlighted in red on the dashboard. | Removes the conflict in the brief | Sales Manager | Class 2 |
| D-02 | Who sees which customer records? | Sales Reps only see contacts and deals assigned to them. Admins can view all records across the company. | Protects lead ownership | Admin / Management | Class 2 |
| D-03 | Can a Paid invoice be edited? | No. Once an invoice is marked Paid, it is locked. Only an Admin can void or adjust it. | Keeps financial records reliable | Finance / Admin | Class 2 |
| D-04 | How are tax rates applied? | Default tax rate set in Company Setup applies automatically to new invoices, with a per-item tax-exempt toggle. | Ensures accurate billing | Finance / Admin | Class 2 |
| D-05 | What happens when a deal is Lost? | User must select or enter a brief loss reason before saving the stage change. | Tracks why deals fail | Sales Manager | Class 2 |

Still unclear:

| Question | Who can answer | By when |
|---|---|---|
| Can a Sales Rep create their own leads, or does the Admin assign all leads to them? | Sales Manager | Class 3 |
| Does the system need downloadable PDF invoices in Phase 1, or only an on-screen printable view? | Product Owner | Class 3 |
```

---

## After Step 3 · Save the user stories

**Prompt 3.1: Save stories**

```text
Update 06-user-stories.md only.
Fill the three tables with the stories below, under "Login & Setup", "Leads & Deals", and "Transactions & Billing".
Keep the IDs and wording exactly as given. Leave the Jira column empty for now.
Show me the change before saving.

Login & Setup:

| ID | Story | Acceptance criteria (Done when...) | Depends on | Jira |
|---|---|---|---|---|
| US-01 | As an Admin, I want to log in and create user accounts with specific roles (Admin or Sales Rep), so that my team has secure access. | Done when users can log in with email/password. Done when Admins can assign roles during user creation. | none | |
| US-02 | As an Admin, I want to configure company details, default currency, and default tax rate, so that all invoices reflect our business settings. | Done when company profile and tax rate save properly. Done when new invoices pull these defaults automatically. | D-04 | |

Leads & Deals:

| ID | Story | Acceptance criteria (Done when...) | Depends on | Jira |
|---|---|---|---|---|
| US-03 | As a Sales Rep, I want to view only the contacts and deals assigned to me, so that my workspace stays focused and private. | Done when I see only my assigned records. Done when I cannot view another rep's leads or deals. | D-02 | |
| US-04 | As a Sales Rep, I want to new leads uncontacted for over 24 working hours to be highlighted in red, so that I follow up before they go cold. | Done when leads older than 24 working hours show a red indicator. Done when logging a contact activity clears the flag. | D-01 | |
| US-05 | As a Sales Rep, I want to move deals across fixed pipeline stages and enter a reason when marking a deal Lost, so that our sales tracking is accurate. | Done when deals move across all 5 stages. Done when saving a "Lost" stage is blocked without a loss reason. | D-05 | |

Transactions & Billing:

| ID | Story | Acceptance criteria (Done when...) | Depends on | Jira |
|---|---|---|---|---|
| US-06 | As a Sales Rep, I want to create an itemized invoice linked to a deal with automatic tax calculation, so that I can bill customers accurately. | Done when line items calculate subtotal + default tax. Done when individual items can be marked tax-exempt. | D-04 | |
| US-07 | As a Sales Rep, I want to mark an invoice as Paid with the payment date and method, so that collected revenue is recorded. | Done when status updates to Paid and locks the invoice from further edits by Sales Reps. | D-03 | |
| US-08 | As an Admin, I want to view dashboard KPIs (Total Leads, Active Deals Value, Paid Revenue, Unpaid Invoices) and void locked invoices if needed, so that I have full financial control. | Done when all 4 KPI cards show real-time totals. Done when only Admins can void a Paid invoice. | D-03 | |
```

**Prompt 3.2: Cross-check the files**

```text
Compare 06-user-stories.md with 05-decisions-log.md.
List any story that goes against a decision, and any decision that has no story yet.
Do not change any files. Just report.
```

---

## After Step 5 · Save the Jira keys

Copy the key list Claude chat gave you after Prompt 5.3 (example keys shown; use yours).

**Prompt 5.1: Record Jira keys**

```text
Update 06-user-stories.md only.
Fill the Jira column using this list. Do not change anything else.
Then add a line at the top: "Jira project: CRM - CRM Portal (Training)".
Show me the change before saving.

US-01 = CRM-5
US-02 = CRM-6
US-03 = CRM-7
US-04 = CRM-8
US-05 = CRM-9
US-06 = CRM-10
US-07 = CRM-11
US-08 = CRM-12
```

---

## End of lab · Summary

**Prompt 6.1: Plan summary**

```text
Read files 01 to 06 in this folder.
Write a short summary at the bottom of README.md under a new heading "My plan summary":
who it is for, top 3 decisions, number of stories, top 3 open questions, Jira project key, next step (Class 3: Working with Jira).
Maximum 10 lines. Show me the change before saving.
```

---

## Useful Claude Code habits

| Do | Why |
|---|---|
| Name the exact file in every prompt | Stops it from changing other files |
| Say "show me the change before saving" | You stay in control |
| Say "do not change any files, just report" when you only want a review | Read-only by design |
| Start a fresh session for a new task | Long sessions lose earlier instructions |
| Type `/exit` when finished | Closes the session cleanly |





## Phase 2 · Claude Code Prompts (Step-by-Step Build Commands)

### Prompt 3.1: Database Schema Migrations & Seeders
> Read `CLAUDE.md`, `00-safety-rules.md`, and the Phase 2 section of `07-dev-specs-and-ui.md`. Create the database migrations for `pipeline_stages`, `payments`, `currencies`, `reminder_logs`, and `audit_logs`, and add the new columns to `deals`, `invoices`, and `settings`. Write a safe data-migration script that seeds the 5 default pipeline stages (locking `Won` and `Lost`) and maps all existing Phase 1 deals to their new `stage_id` without any data loss.

### Prompt 3.2: Admin Audit Logs & Custom Pipeline Builder
> Implement the append-only `AuditService` and hook it into all record deletions, user role updates, and settings changes. Then build the Admin-only Custom Pipeline Stage Builder APIs and UI (`/settings/pipeline` per `08-ui-design.md`), ensuring `Won` and `Lost` cannot be deleted or renamed, and stages with active deals cannot be deleted.

### Prompt 3.3: Multi-Currency & Partial Payments Module
> Implement the `currencies` management settings and upgrade the Invoices module (`POST /api/invoices/:id/payments` and UI modal per `08-ui-design.md`). Ensure `locked_exchange_rate` is saved at invoice creation, overpayments are blocked, invoice status auto-updates (`Unpaid` -> `Partially Paid` -> `Paid`), and Executive Dashboard KPIs convert all figures to the base currency.

### Prompt 3.4: Bulk CSV Import & Export
> Implement CSV export endpoints (`GET /api/export/:resource`) for Contacts, Deals, and Invoices, and build the Bulk Contact CSV Import flow (`GET /api/contacts/csv-template` and `POST /api/contacts/import`). Follow all guardrails in `00-safety-rules.md` (2 MB / 1,000-row limit, formula-injection sanitization, duplicate phone/email skipping, and downloadable `errors.csv` report).

### Prompt 3.5: Automated Email & WhatsApp Reminders
> Create the abstract `NotificationService` (supporting Email and WhatsApp via `.env` with a safe dry-run mode when `ENABLE_LIVE_NOTIFICATIONS` is false). Implement the `checkLeadSLA` (hourly) and `checkOverdueInvoices` (daily) cron jobs, logging every notification in `reminder_logs` to guarantee idempotency and prevent duplicate alerts.

### Prompt 3.6: Phase 2 Automated Tests
> Write unit and integration tests covering all 5 testing requirements listed in the Phase 2 section of `CLAUDE.md` (partial payment states & overpayment block, multi-currency KPI conversion, CSV duplicate/formula sanitization, locked pipeline stage protection, and cron job idempotency).
