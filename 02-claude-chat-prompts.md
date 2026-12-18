# 02 · Prompts for Claude (Chat)

Use these in **Claude Enterprise chat**. Start **one new chat** for the whole lab and keep using it, because Step 5 needs everything from the earlier steps.
Every prompt below is complete and ready to paste. If your group agrees different answers in Step 2, change only those lines.

---

## Step 1 · Ask: find the gaps (7 min)

**Prompt 1.1: Share the brief**

```text
You are helping a team plan a custom CRM (Customer Relationship Management) portal. This is a training brief.

Goal: Review the brief below and find what is missing before any work starts.
Context: The users are internal sales representatives who manage leads/deals and admins who configure the system and track financial transactions.
Constraints: Do not invent answers. Do not write code. Keep it high level for business executives.
Output: Four short lists with these headings: Gaps, Assumptions, Conflicts, Questions.
Under Questions, mark each one as Blocking or Not blocking.

Brief:
Who it's for: Internal Sales Representatives who manage customer leads and deals, and System Admins who handle initial setup, user access, and billing oversight.
The problem: Today customer data, call notes, and invoices are scattered across Excel sheets, WhatsApp, and emails. Leads are forgotten, duplicate contacts are created, and management has no real-time visibility into pending invoices or closed deals.
What a good result looks like: Users can securely log in based on their role. Admins can configure company settings (currency, tax, logo) and create user accounts. Sales reps can add contacts, move deals through fixed pipeline stages (New, Contacted, Proposal Sent, Won, Lost), and create itemized invoices. Payments can be marked as Paid or Unpaid, and a dashboard shows key KPIs. All new leads should be contacted within 24 hours.
Out of scope (for now): Bulk CSV import, automated WhatsApp/email reminders, partial payments, and multi-currency conversion.
Notes: Sales reps follow up on leads whenever they get time between meetings. Only Admins can delete records.
```

**Prompt 1.2: Rank the questions**

```text
Rank your Questions list from most to least important for a business decision-maker.
Return a table with: #, Question, Why it matters, Blocking (Yes/No).
Keep it to the top 10.
```

**Check:** Did Claude spot the conflict between "new leads contacted within 24 hours" and "sales reps follow up whenever they get time"? If not, point it out and ask it to look again.

---

## Step 2 · Decide: agree the answers (8 min)

The group picks the top 5 questions and the trainer answers them as the client. These are the agreed answers:

**Prompt 2.1: Record the decisions**

```text
Here are the answers our group agreed for the top 5 questions.
Turn them into a decisions table with: ID (D-01 to D-05), Question, Decision, Reason, Owner.
Do not change the meaning of any decision. If an answer is unclear, list it under "Still unclear" instead of guessing.

Answers:
1. Is "contacted within 24 hours" a hard rule or a target? - A target of 24 working hours. Uncontacted leads waiting longer are highlighted in red on the dashboard. Owner: Sales Manager.
2. Who sees which customer records? - Sales Reps only see contacts and deals assigned to them. Admins can view all records across the company. Owner: Admin / Management.
3. Can a Sales Rep edit an invoice after it is marked Paid? - No. Once an invoice is marked Paid, it is locked. Only an Admin can void or adjust it. Owner: Finance / Admin.
4. How are tax rates applied to invoices? - The default tax rate set by the Admin in Company Setup applies automatically to all new invoices, though it can be toggled off per item if tax-exempt. Owner: Finance / Admin.
5. What happens when a deal is marked "Lost"? - The user must select or type a brief loss reason before saving the stage change. Owner: Sales Manager.

Still unclear:
- Can a Sales Rep create their own leads, or does the Admin assign all leads to them?
- Does the system need downloadable PDF invoices in Phase 1, or only an on-screen printable view?
```

---

## Step 3 · Write: draft the user stories (11 min)

**Prompt 3.1: Draft the stories**

```text
Using the brief and our decisions table, draft user stories for three core areas only: Login & Setup, Leads & Deals Pipeline, and Basic Transactions (Invoices/Payments).

Format for each story:
"As a <user>, I want <action>, so that <value>."
Then 2-4 acceptance criteria written as "Done when ...".

Constraints: Maximum 8 stories. One user per story. No technical design or code.
Mark any story that depends on a question that is still unclear.
Output: A table with ID (US-01...), Story, Acceptance criteria, Depends on (decision ID).
```

Now **edit the stories yourself.** Compare them with the edited set in `06-user-stories.md` and agree the final wording as a group.

---

## Step 4 · Check: let Claude review itself (2 min)

**Prompt 4.1: Self-check**

```text
Review the stories above.
For each one, tell me: Is the user clear? Is the value clear? Can it be tested?
List the three weakest stories and suggest a better version of each.
Which parts of your answer are you least sure about?
```

---

## Step 5 · Put the plan into Jira (5 min)

Jira project: **CRM Portal (Training)**, key **CRM**. It starts empty.
For this step, the Jira (Atlassian) connector must be switched on in Claude.

> **Who runs what:** everyone runs 5.1 and 5.2. **Only the group lead or trainer runs 5.3, once,** so the board is not filled with duplicates.

**Prompt 5.1: Check the project (read-only)**

```text
Using the Jira connector, open the Jira project with key CRM.
Tell me the project name, which issue types it has (Epic, Story, Task), and how many issues it contains now.
Do not create, change or delete anything.
```

**Prompt 5.2: Prepare the Jira plan (preview only)**

```text
Using our decisions table and our final user stories from this chat, prepare a plan for Jira project CRM.
Do not create anything yet. Show me the plan only.

Rules:
- 4 Epics: "Login & Setup", "Leads & Deals", "Transactions & Billing", "Invoices Advanced" (Invoices Advanced stays empty for homework).
- One Story for each user story. Summary starts with its ID, for example "US-01 Admin login and role setup".
- Story description: the full story sentence, then the acceptance criteria as a checklist, then "Depends on: D-0X".
- Each Story sits under its Epic.
- One Task for each "Still unclear" item, summary starting with "Question:", label open-question.
- Add the label class2 to every issue.

Output: a table with Issue type, Summary, Parent epic, Labels, and a short description preview.
```

**Prompt 5.3: Create in Jira (group lead or trainer only, after the group approves 5.2)**

```text
I approve the plan above. Create the issues in Jira project CRM exactly as shown:
Epics first, then each Story under its Epic, then the Tasks.
Do not create anything that is not in the plan. Do not edit or delete any existing issue.
When finished, list each ID (US-01 to US-08 and the questions) with its new Jira key and link.
```

---

## Extra prompts (if you finish early)

**Spot the risks**
```text
From an executive point of view, list the top 5 business risks in this CRM portal plan and one way to reduce each. Keep each to one line.
```

**One-slide summary**
```text
Summarise our CRM plan for a manager in 6 bullet points: who it is for, the problem, what we will build first, key decisions, open questions, and next step.
```




## Phase 2 · Claude Chat Prompts (Planning & Architecture Review)

### Prompt 2.1: Full Phase 2 Spec & Alignment Check
> We have updated our project documentation (`00-safety-rules.md` through `08-ui-design.md` and `CLAUDE.md`) for Phase 2 (Growth & Automation). Please read all Phase 2 sections across these files and confirm:
> 1. Are there any conflicts between Phase 1 and Phase 2 database schemas?
> 2. Are all edge cases covered for Bulk CSV Import, Partial Payments, Multi-Currency rate locking, Custom Pipeline Stages, and Automated Email/WhatsApp Reminders?
> 3. Summarize the exact order in which we should build and migrate Phase 2 modules without breaking existing Phase 1 data.

### Prompt 2.2: Edge Case & Financial Logic Verification
> Review the Phase 2 invoicing and dashboard KPI rules in `07-dev-specs-and-ui.md` and `00-safety-rules.md`. Walk through a concrete example where we have invoices in USD, AED, and PKR (base currency) with partial payments recorded, and verify the exact SQL/ORM aggregation formulas needed for the Executive Dashboard.
