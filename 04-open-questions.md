# 04 · Open Questions

> **Note:** Track all identified gaps, assumptions, conflicts, and ranked questions here before moving to development.

## Gaps, assumptions and conflicts
- Gaps: no duplicate contact rules, no invoice lock policy, no loss-reason requirement, dashboard KPIs not listed
- Assumptions: only Admins can delete records; pipeline stages are fixed in Phase 1
- Conflicts: "new leads contacted within 24 hours" vs "sales reps follow up whenever they get time between meetings"

## Questions

| # | Question | Why it matters | Blocking | Status |
|---|---|---|---|---|
| 1 | Is "contacted within 24 hours" a hard rule or a target? | The brief contradicts itself on follow-up time | Yes | Answered - see D-01 |
| 2 | Who sees which customer records? | Data privacy and lead ownership between reps | Yes | Answered - see D-02 |
| 3 | Can a Sales Rep edit an invoice after it is marked Paid? | Prevents unauthorized changes to financial records | Yes | Answered - see D-03 |
| 4 | How are tax rates applied to invoices? | Ensures accurate billing and tax compliance | Yes | Answered - see D-04 |
| 5 | What happens when a deal is marked "Lost"? | Management needs to know why deals are failing | Yes | Answered - see D-05 |
| 6 | Can a Sales Rep create their own leads, or does Admin assign them? | Decides lead entry permissions and workflow | Yes | Still unclear |
| 7 | Does Phase 1 need downloadable PDF invoices or just printable view? | Affects invoice document formatting scope | No | Still unclear |
| 8 | What happens if duplicate contacts are entered? | Duplicate records are one of today's main problems | No | Open |
| 9 | Which payment methods should be listed in Phase 1? | Standardizes payment tracking (Cash, Bank Transfer, etc.) | No | Open |
| 10 | What exact KPIs should appear on the main dashboard? | "Key KPIs" is not explicitly defined in the brief | No | Open |


## Phase 2 · Open Questions & Clarifications

1. **WhatsApp Provider:** Which provider will be used for automated WhatsApp reminders (Meta Cloud API, Twilio, or a local gateway)? *Decision: Build an abstract `NotificationService` so the provider can be swapped via `.env` keys.*
2. **CSV Import Row Limit:** What is the maximum number of rows allowed per CSV upload to prevent server timeouts? *Decision: 1,000 rows (max 2 MB) per file.*
3. **Multi-Currency Exchange Rates:** Should exchange rates be fetched via a third-party API or managed manually by the Admin? *Decision: Manual rate table managed by Admin in Settings, locked onto each invoice at creation time.*
4. **Overdue Invoice Trigger:** After how many days past the due date should an invoice reminder fire, and how often should it repeat? *Decision: 1 day overdue, repeating every 3 days (max 3 reminders).*
5. **Deleting Custom Pipeline Stages:** What happens to existing deals if an Admin deletes a custom stage? *Decision: Block deletion if active deals exist in that stage; require Admin to move deals first.*
