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