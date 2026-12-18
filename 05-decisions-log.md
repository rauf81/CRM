# 05 · Decisions Log

> **Note:** Record all agreed answers from Step 2 here. Do not change the meaning of any decision once approved.

## Decisions

| ID | Question | Decision | Reason | Owner | Date |
|---|---|---|---|---|---|
| D-01 | Is 24 hours a hard rule or a target? | Target of 24 working hours. Uncontacted leads waiting longer are highlighted in red on the dashboard. | Removes the conflict in the brief | Sales Manager | Phase 1 |
| D-02 | Who sees which customer records? | Sales Reps only see contacts and deals assigned to them. Admins can view all records across the company. | Protects lead ownership | Admin / Management | Phase 1 |
| D-03 | Can a Paid invoice be edited? | No. Once an invoice is marked Paid, it is locked. Only an Admin can void or adjust it. | Keeps financial records reliable | Finance / Admin | Phase 1 |
| D-04 | How are tax rates applied? | Default tax rate set in Company Setup applies automatically to new invoices, with a per-item tax-exempt toggle. | Ensures accurate billing | Finance / Admin | Phase 1 |
| D-05 | What happens when a deal is Lost? | User must select or enter a brief loss reason before saving the stage change. | Tracks why deals fail | Sales Manager | Phase 1 |

## Still unclear

| Question | Who can answer | By when |
|---|---|---|
| Can a Sales Rep create their own leads, or does the Admin assign all leads to them? | Sales Manager | Before Sprint 1 |
| Does the system need downloadable PDF invoices in Phase 1, or only an on-screen printable view? | Product Owner | Before Sprint 1 |



## Phase 2 · Architecture & Product Decisions

* **D-01 (Backward Compatibility):** Existing hardcoded Phase 1 deal stages will be migrated into a `pipeline_stages` table without altering deal IDs or historical data.
* **D-02 (Invoice Exchange Rate Locking):** When a multi-currency invoice is created, the active exchange rate relative to the base currency (e.g., PKR) is saved directly on the invoice (`locked_exchange_rate`) so historical KPIs never shift when rates change later.
* **D-03 (Partial Payments Ledger):** Every installment is stored as an individual row in a `payments` table. Invoice status (`Unpaid`, `Partially Paid`, `Paid`) is auto-calculated from the sum of payments.
* **D-04 (CSV Import Behavior):** Duplicate rows (matching existing normalized email or phone) or invalid rows are skipped rather than failing the entire upload, and returned in a downloadable `errors.csv` file.
* **D-05 (Immutable Final Stages):** Admins can add, rename, and reorder middle pipeline stages, but `Won` and `Lost` remain system-locked final states.
