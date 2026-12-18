# 00 · Safety Rules: No Leaks

Read this before you open Claude or Claude Code. These rules apply to every class.

## Never paste into Claude or Claude Code

- Real customer, client, supplier or staff names
- Email addresses, phone numbers, CNIC or ID numbers, home addresses
- Real prices, discounts, contracts, salaries or financial figures
- Account numbers, order numbers or invoice numbers from real systems
- Passwords, API keys, tokens, connection strings or VPN details
- Source code from client or company systems (including TFS)
- Screenshots of real systems, dashboards or emails
- Anything marked confidential, or anything your company policy forbids

## Always do this

1. **Use made-up data only.** The portal brief in `01-portal-brief.md` is fictional. Keep it that way.
2. **Label before you paste.** If you want help with a real-world example, swap the details for labels first:
   `[CUSTOMER_A]`, `[COMPANY_1]`, `[EMAIL_1]`, `[ORDER_1]`, `[AMOUNT_1]`.
3. **Use your company Enterprise account,** not a personal Claude account.
4. **Use Claude Code only in this lab folder.** Never open it in a real company or client folder.
5. **Approve every file change.** If Claude Code asks to change a file you didn't mention, say no.
6. **Jira: the training project only.** The Jira connector is used only with project **OP – CRM Portal (Training)**. Claude shows the plan first and creates nothing until a person says yes. Never ask it to edit or delete issues, and never point it at a real work project.
7. **Don't share chat links** outside the class group.

## Before you press Enter, check

| Check | Yes / No |
|---|---|
| Is every name, number and company made up or labelled? | |
| Is there any password, key or link to a real system? | |
| Would I be comfortable if my compliance team read this? | |

If you are unsure, don't paste it. Ask the Developer.

## If something slips

Stop. Delete the message or the chat. Tell the trainer straight away so it can be handled through your company process. A quick report causes far less trouble than a hidden mistake.



## Phase 2 · Additional Safety & Guardrail Rules

### 1. CSV Import & File Upload Safety
* **File Validation:** Only accept `.csv` MIME types (`text/csv`, `application/vnd.ms-excel`). Reject files larger than **2 MB** or exceeding **1,000 rows**.
* **CSV Formula Injection Protection:** Sanitize all imported string fields starting with `=`, `+`, `-`, or `@` by prefixing a single quote (`'`) so exported CSVs never execute malicious formulas in Excel.
* **Atomic Row Processing:** Wrap individual row inserts safely so a malformed row skips cleanly with an error reason instead of crashing the server.

### 2. Automated Messaging (WhatsApp & Email) Guardrails
* **Idempotency / Anti-Spam:** Never send a reminder without first checking `reminder_logs`. A lead SLA alert must fire **at most once** per deal; overdue invoice alerts must respect the cooldown period (max 3 reminders, 3 days apart).
* **Dry-Run / Sandbox Mode:** If `ENABLE_LIVE_NOTIFICATIONS` is not explicitly set to `true` in `.env`, log reminders to the console/database without hitting external WhatsApp/SMTP APIs.
* **No Hardcoded Credentials:** All WhatsApp API tokens, phone IDs, and SMTP secrets must strictly reside in environment variables.

### 3. Financial & Multi-Currency Integrity
* **Strict Overpayment Prevention:** Backend validation must reject any partial payment where `payment.amount > (invoice.total - invoice.amount_paid)` or `payment.amount <= 0`.
* **Immutable Exchange Rates:** Once an invoice is generated, its `locked_exchange_rate` must never be altered by subsequent Admin updates to the `currencies` table.

### 4. Pipeline & Audit Log Protection
* **System-Locked Stages:** Backend middleware must block any `DELETE` or `RENAME` request on `Won` and `Lost` pipeline stages, regardless of UI state.
* **Append-Only Audit Logs:** The `audit_logs` table must never have `UPDATE` or `DELETE` API endpoints—even for Admins.
