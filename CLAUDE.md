# CLAUDE.md · Project Instructions & Rules

## Lab Scope & Purpose
This folder is used for **planning and documentation only** for the **Custom CRM Portal (Phase 1 MVP)**.
- **Do NOT write any application code**, install packages, or initialize a software project.
- Your only job is to read, review, and update the Markdown (`.md`) planning files when explicitly instructed.

## Strict Safety & Editing Rules
1. **Show Before Saving:** Always show the exact diff/changes you plan to make and ask for approval before saving any file.
2. **Targeted Edits Only:** Only modify the exact file(s) named in the user's prompt. Never touch or create unrequested files.
3. **Preserve Structure:** Keep existing file headings, top notes, and table formats intact unless told otherwise.
4. **No Guessing:** Never invent requirements, decisions, or answers. If something is unclear, flag it under "Still unclear" or ask the user.
5. **Read-Only Mode:** When asked to review, check, or summarize files, operate strictly in read-only mode without modifying anything.

## File Map (Sequence Order)
- `00-safety-rules.md` — Core safety guardrails.
- `01-portal-brief.md` — Starting project brief (CRM Portal Phase 1).
- `02-claude-chat-prompts.md` — Prompts used in Claude Chat to generate gaps, decisions, and stories.
- `03-claude-code-prompts.md` — Prompts used here in Claude Code to save updates into files `04`–`06`.
- `04-open-questions.md` — Gaps, assumptions, conflicts, and ranked questions.
- `05-decisions-log.md` — Agreed answers (`D-01` to `D-05`) and still-unclear items.
- `06-user-stories.md` — Final user stories (`US-01` to `US-08`) and Jira issue keys.
- "07-dev-specs-and-ui.md"


## Phase 2 · Engineering & Coding Guidelines

* **Zero-Downtime Migrations:** Always backfill `deals.stage_id` before deprecating `deals.stage`.
* **Exact Decimal Math:** Use `DECIMAL(12,2)` for money and `DECIMAL(12,6)` for exchange rates—never `FLOAT`.
* **Service Abstraction:** Route all emails and WhatsApp messages through `NotificationService` (respecting `ENABLE_LIVE_NOTIFICATIONS` dry-run flag) and all deletions/settings edits through `AuditService`.
* **Mandatory Test Coverage:** Every Phase 2 PR must include tests for partial payments, base-currency KPI aggregation, CSV sanitization, locked pipeline stages, and reminder idempotency.
