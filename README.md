# Class 2 Lab · Custom CRM Portal Planning

This folder contains the planning documentation for the **Custom CRM Portal (Phase 1 MVP)**.

## Lab Rules & Workflow
- **Documentation Only:** Today we are using Claude Code only to update and verify the `.md` planning files—no software code is being written.
- **Step-by-Step Sequence:** Work through `01-portal-brief.md`, `02-claude-chat-prompts.md`, and `03-claude-code-prompts.md` to populate files `04` through `06`.
- **Approval Required:** Always review the proposed file changes before approving Claude Code to save them.
- **Strict File Scope:** Only modify the exact file(s) specified in each prompt.

## Folder Contents
- `00-safety-rules.md` — Safety guidelines
- `01-portal-brief.md` — Project brief (CRM Portal)
- `02-claude-chat-prompts.md` — Planning prompts for Claude Chat
- `03-claude-code-prompts.md` — File update prompts for Claude Code
- `04-open-questions.md` — Identified gaps and ranked questions
- `05-decisions-log.md` — Agreed project decisions
- `06-user-stories.md` — Final user stories and acceptance criteria

## My plan summary
- **Who it is for:** Internal Sales Reps and System Admins using the Custom CRM Portal (Phase 1 MVP).
- **Top 3 decisions:** D-01 24 working hours is a target, and late leads show in red. D-02 Reps see only their own records. D-03 Paid invoices are locked, and only Admins can void or adjust them.
- **Stories:** 8 (US-01 to US-08).
- **Top 3 open questions:** Can Reps create their own leads (Q6)? PDF invoices or a printable view only (Q7)? What happens with duplicate contacts (Q8)?
- **Jira project key:** CRM
- **Next step:** Push stories to Jira.





## Phase 2 · Growth & Automation (Added Features)
* **Bulk CSV Import/Export:** Bulk contact onboarding with duplicate detection and CSV reporting across Contacts, Deals, and Invoices.
* **Automated Reminders:** Scheduled Email and WhatsApp notifications for 24-hour uncontacted leads and overdue invoices.
* **Partial Payments & Multi-Currency:** Installment ledger tracking (`Partially Paid`) and multi-currency invoicing with locked exchange rates.
* **Custom Pipeline Builder & Audit Logs:** Admin-configurable sales stages and tamper-proof activity logs.

### New Phase 2 Environment Variables (`.env`)
```env
ENABLE_LIVE_NOTIFICATIONS=false
WHATSAPP_PROVIDER=meta # meta | twilio
WHATSAPP_API_TOKEN=your_token_here
WHATSAPP_PHONE_NUMBER_ID=your_phone_id
SMTP_HOST=https://example.com
SMTP_PORT=587
SMTP_USER=user@example.com
SMTP_PASS=your_password
```
