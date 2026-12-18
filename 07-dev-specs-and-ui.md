# 07 · Dev Specs & UI

> **Note:** Describes what is built in `backend/CrmApi` and `frontend/` for Phase 1, written from the code as it stands. Story IDs (US-xx) and decisions (D-xx) come from `05-decisions-log.md` and `06-user-stories.md`.

## Stack
| Layer | Technology |
|---|---|
| Backend | ASP.NET Core Web API (`net10.0`), EF Core + SQL Server, JWT auth |
| Frontend | Angular 21 (standalone components, lazy-loaded routes), Tailwind CSS |
| Local URLs | API `http://localhost:5199` · Frontend `http://localhost:4200` |

## Roles & access
| Role | Access |
|---|---|
| Admin | Everything, including Team & Settings (`/team`), user creation, company settings, void invoices |
| Sales Rep | Dashboard, Leads & Contacts, Deals Pipeline, Invoices |

## Data model (`Models/Entities.cs`)
| Entity | Key fields | Story / decision |
|---|---|---|
| User | FullName, Email, PasswordHash, Role (Admin/SalesRep), IsActive | US-01 |
| CompanySettings (single row) | CompanyName, LogoUrl, Currency (default USD), DefaultTaxRate (%), Address | US-02, D-04 |
| Contact | FullName, Email, Phone, CompanyName, AssignedToUserId, LastContactedAt (null = never contacted) | US-03, US-04, D-01, D-02 |
| Deal | Title, Value, Stage, LossReason, ContactId, AssignedToUserId | US-05, D-05 |
| ActivityNote | ContactId, DealId?, AuthorUserId, Note | US-04 |
| Invoice | InvoiceNumber, DealId, ContactId, Status, TaxRate (snapshot), Subtotal, TaxAmount, Total, IssueDate, DueDate, PaidDate, PaymentMethod, VoidReason | US-06, US-07, D-03, D-04 |
| InvoiceItem | Description, Quantity, UnitPrice, IsTaxExempt | US-06, D-04 |

**Enums:** DealStage = New, Contacted, ProposalSent, Won, Lost · InvoiceStatus = Unpaid, Paid, Void.

## API endpoints
| Area | Endpoints | Auth |
|---|---|---|
| Auth | `POST /api/auth/login`, `GET /api/auth/me` | login public; me any signed-in user |
| Users | `GET`, `POST /api/users` | Admin |
| Settings | `GET /api/settings`, `PUT /api/settings` | GET any signed-in user; PUT Admin |
| Contacts | `GET`, `POST /api/contacts`; `GET`, `PUT /api/contacts/{id}`; `GET`, `POST /api/contacts/{id}/activities` | Admin or Sales Rep |
| Deals | `GET`, `POST /api/deals`; `GET`, `PUT /api/deals/{id}`; `POST /api/deals/{id}/stage` | Admin or Sales Rep |
| Invoices | `GET`, `POST /api/invoices`; `GET`, `PUT /api/invoices/{id}`; `POST /api/invoices/{id}/pay` | Admin or Sales Rep |
| Invoices | `POST /api/invoices/{id}/void` | Admin only |
| Dashboard | `GET /api/dashboard` | Admin or Sales Rep |

## UI screens (`app.routes.ts`)
| Route | Screen | Guard |
|---|---|---|
| `/login` | Login | public |
| `/dashboard` | Dashboard (default landing) | signed in |
| `/leads` | Leads & Contacts | signed in |
| `/deals` | Deals Pipeline | signed in |
| `/invoices` | Invoice list | signed in |
| `/invoices/new` | Create invoice | signed in |
| `/invoices/:id` | Invoice detail (printable) | signed in |
| `/invoices/:id/edit` | Edit invoice | signed in |
| `/team` | Team & Settings | Admin only |

## Layout
- Left sidebar, dark slate, 240 px wide, collapsible to 64 px (icon-only). Logo tile "C" + "CRM Portal".
- Sidebar items: Dashboard, Leads & Contacts, Deals Pipeline, Invoices, and Team & Settings (Admin only). The active item is highlighted in primary colour.
- Top bar, white, 64 px high: user full name, role badge (Admin = indigo, Sales Rep = slate), Logout button.
- Main content area on a light canvas background with 24 px padding.
- Print: sidebar and top bar are hidden (`no-print`) so invoices print cleanly.

## Design tokens (`styles.css`)
| Token | Value |
|---|---|
| Primary | `#4F46E5` (hover `#4338CA`) |
| Success | `#10B981` |
| Danger | `#EF4444` |
| Canvas background | `#F8FAFC` |
| Text | `#0F172A` |
| Font | System sans-serif stack (`ui-sans-serif`, Segoe UI, Roboto) |

**Reusable styles:** `card` (white, rounded-xl, border, light shadow), `btn-primary` / `btn-secondary` / `btn-danger`, `input`, `label`, `badge` (pill), `th` / `td` (table cells), `error` (small red text).

## Still unclear
- Whether this file should also describe wireframes or a design from Figma/Canva; none was provided, so this draft covers only the implemented UI.
- How the "24 working hours" rule (D-01) is calculated was not checked in code for this draft.
- Business rules inside each controller (e.g. rep-only record filtering, Paid-invoice locking) were not verified here; the table above lists only routes and role attributes.




## Phase 2 · Technical Specifications (Database, APIs & Workers)

### 1. Database Schema Changes
* **New Table `pipeline_stages`:** `id`, `name` (unique), `order_index`, `is_system_locked` (bool), `created_at`.
* **New Table `payments`:** `id`, `invoice_id` (FK), `amount` (`DECIMAL 12,2`), `payment_date`, `method`, `reference_note`, `recorded_by` (FK), `created_at`.
* **New Table `currencies`:** `code` (PK, e.g., `PKR`, `USD`), `symbol`, `exchange_rate_to_base` (`DECIMAL 12,6`), `is_active` (bool).
* **New Table `reminder_logs`:** `id`, `entity_type` (`LEAD_SLA` | `INVOICE_OVERDUE`), `entity_id`, `channel` (`EMAIL` | `WHATSAPP`), `recipient`, `status`, `sent_at`.
* **New Table `audit_logs`:** `id`, `user_id` (FK), `action`, `entity_type`, `entity_id`, `metadata_json`, `created_at`.
* **Alter `deals`:** Add `stage_id` (FK -> `pipeline_stages.id`) and backfill from Phase 1 `stage` values.
* **Alter `invoices`:** Add `due_date`, `currency_code`, `locked_exchange_rate` (`DECIMAL 12,6`), `amount_paid` (`DECIMAL 12,2`), and add `'Partially Paid'` to `status`.
* **Alter `settings`:** Add `enable_email_reminders` (bool) and `enable_whatsapp_reminders` (bool).

### 2. Scheduled Background Workers
* **`checkLeadSLA` (Hourly):** Alerts assigned Sales Rep for `New` deals >24h old with no `LEAD_SLA` record in `reminder_logs`.
* **`checkOverdueInvoices` (Daily at 09:00):** Alerts client for `Unpaid`/`Partially Paid` invoices past `due_date` (max 3 alerts, 3-day gap).
