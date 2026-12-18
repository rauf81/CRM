# 08 · UI Design

> **Note:** Screen-by-screen UI design for the CRM Portal Phase 1, written from the built Angular frontend (`frontend/src/app/pages/`). Global layout and design tokens are in `07-dev-specs-and-ui.md`. Story IDs (US-xx) and decisions (D-xx) refer to `06-user-stories.md` and `05-decisions-log.md`.

## Shared patterns
| Pattern | Design |
|---|---|
| Page header | Title (2xl, semibold) on the left; primary action button on the right |
| Lists | White `card` containing a table; rows divided by light lines; empty state text ("No contacts yet.") |
| Forms / dialogs | Centred modal card over a dark translucent backdrop; Cancel (secondary) + Save (primary) buttons bottom-right |
| Status badges | Rounded pill. Green = Won / Paid, Red = Lost / Void / Overdue, Amber = Unpaid, Grey = other |
| Errors | Small red text under the form or field |
| Loading | Plain grey "Loading…" text |

## 1. Login (`/login`) · US-01
- Centred card (max 384 px) on the canvas background.
- Primary-colour "C" logo tile, heading "Sign in to CRM Portal".
- Fields: Email, Password. Full-width "Sign in" button; shows "Signing in…" and is disabled while busy or the form is invalid.
- Error message appears above the button. On success, goes to Dashboard.

## 2. Dashboard (`/dashboard`) · US-08
- Four KPI cards in a row (2 columns on small screens, 4 on wide): **Total Leads**, **Active Deals Value** (currency), **Paid Revenue** (green, currency), **Unpaid Invoices** (count).
- **Overdue Leads (>24h)** card: red heading with a count badge. Each row shows name, company, added date and owner, with a "Follow up" button linking to Leads. Empty state: "No overdue leads. Nice work."
- **Recent Deals** table: Deal, Contact, Stage badge, Value (right-aligned).

## 3. Leads & Contacts (`/leads`) · US-03, US-04
- Header button: **+ New contact**.
- Table columns: Name, Company, Email / Phone (phone in grey under email), Owner, Last contacted ("Never" if empty), and row actions.
- Overdue contacts: whole row tinted light red, with a red **Overdue** badge next to the name (D-01).
- Row actions: **Log activity**, **Edit**.
- **New / Edit contact modal:** Full name (required), Email, Phone, Company. Admins also get an "Assigned to" dropdown.
- **Activity modal:** note says logging an activity clears the overdue flag. One-line input ("e.g. Called, left voicemail") with a Log button, and a scrollable history list showing note text, author and date.

## 4. Deals Pipeline (`/deals`) · US-05
- Header: **Board / Table** toggle and **+ New deal** button.
- **Board view:** five columns, one per stage: New, Contacted, Proposal Sent, Won, Lost. Each column has a grey background, stage name (Won green, Lost red) and a count.
- Deal card: title, contact name, value, loss reason (red, if any), and a stage dropdown. Cards can also be dragged between columns.
- **Table view:** Deal, Contact, Owner, Stage (dropdown, loss reason below), Value.
- **Lost dialog:** moving a deal to Lost opens "Why was '<deal>' lost?" with a required reason box and a red **Mark as Lost** button. It stays disabled until a reason is entered (D-05).
- **New deal modal:** Title, Value, Contact (dropdown).

## 5. Invoices list (`/invoices`) · US-06, US-07
- Header button: **+ New invoice**.
- Columns: Number (link to detail), Deal / Contact, Issued date, Status badge, Total (in the invoice's currency).
- Status badges: Unpaid (amber), **Paid (Locked)** (green), Void (grey).

## 6. Invoice form (`/invoices/new`, `/invoices/:id/edit`) · US-06, D-04
- Card (max 896 px): **Deal** dropdown and **Due date**.
- **Line items:** columns Description, Qty, Unit price, Tax-exempt checkbox, and a remove (✕) button. **+ Add item** button; at least one line must remain.
- Live totals box on the right: Subtotal, Tax (shows the rate %), Total. Tax applies only to lines not marked exempt.
- Edit mode keeps the tax rate the invoice was created with, and the deal cannot be changed. Only Unpaid invoices can be edited here; others redirect to the detail page.
- Buttons: Cancel, **Save invoice**.

## 7. Invoice detail (`/invoices/:id`) · US-07, US-08
- **Action bar** (hidden when printing): Back, then by status/role:
  - Unpaid: **Edit**, **Mark as Paid**
  - Paid + Admin: **Adjust (Admin)**
  - Not Void + Admin: **Void** (red)
  - Always: **Print**
- **Printable invoice card** (max 768 px): company name and address top-left; "INVOICE", number and status badge top-right; "Billed to" (contact, deal title) with issue, due and paid dates (paid date shows method); items table (Description, Qty, Unit, Amount, "(tax-exempt)" tag); Subtotal / Tax / Total; void reason in red if voided.
- **Record payment modal:** Payment date (defaults to today), Method dropdown, and a note that once paid only an Admin can adjust or void.
- **Void modal:** required reason, red **Void invoice** button.

## 8. Team & Settings (`/team`, Admin only) · US-01, US-02
- Two cards side by side on wide screens.
- **Company settings:** Company name, Currency (3-letter code, upper-case), Default tax rate (%), Logo URL, Address, **Save settings**. A green "Settings saved." or red error appears after saving.
- **Users:** list of name, email and role badge (Admin indigo, Sales Rep grey), then an **Add user** form: Full name, Email, Password (min 8 characters), Role (Sales Rep or Admin), **Create user**.

## Still unclear
- No external design (Figma/Canva) or wireframe was provided, so this describes the built UI only.
- Mobile layout is only partly known: the code uses responsive columns, but small-screen behaviour was not tested in a browser.
- The list of payment methods is defined in `core/models.ts` and is not copied here.



## Phase 2 · UI Design & Screen Specifications

* **Contacts Header:** Add `Import CSV` (opens drag-and-drop modal with sample template & error report download) and `Export CSV` buttons.
* **Invoice Detail & Creation:** Add `Currency` selector on create form; add `+ Add Payment` modal and a **Payment History Ledger** table on invoice view; show `Partially Paid` badge.
* **Admin Settings Tabs:** Add three new tabs:
  1. `Pipeline` (`/settings/pipeline`): Sortable stage list with inline rename, `+ Add Stage`, and locked `Won`/`Lost` rows at the bottom.
  2. `Currencies & Reminders` (`/settings/automation`): Editable exchange rate table + Email/WhatsApp reminder toggles.
  3. `Audit Logs` (`/settings/audit-logs`): Filterable, read-only table with a JSON diff drawer.
* **Dashboard KPIs:** Update Pending Invoices to show remaining `balance_due` and display base-currency conversion note.
