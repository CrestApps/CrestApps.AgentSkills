# Contract to Cash

How a proposal becomes money: which module owns each step, what to turn on, the order to set it up, and the example workflows.

## Steps and Owners

| Step | Module (skill) | Hands over |
|---|---|---|
| The company and its people | Accounts (`orchardcore-accounts`) | The party every later record names |
| An offer with a monthly plan, hours and one-time work | Proposals (`orchardcore-proposals`) on Invoicing's estimates | A frozen offer with a link |
| Reminders while it isn't signed | Follow-ups (`orchardcore-follow-ups`) | Nothing; they stop when it is answered |
| The signature on the proposal and master agreement | Signatures (`orchardcore-signatures`), Waivers | The signed copy with its evidence |
| Term, hours, renewal | Agreements (`orchardcore-agreements`) | An active agreement with balances |
| What it costs each period, and hours past the plan | Agreement Billing (`orchardcore-agreement-billing`) | Issued invoices, collected by hand or charged when due |
| The invoice and what is owed | Invoicing and Transactions (`orchardcore-invoicing`, `orchardcore-transactions`) | A ledger entry, reminders, a receipt |
| Permission to charge | Payment Authorizations (`orchardcore-payment-authorizations`) | A signed authorization every charge is checked against |
| Money from a bank account | Bank Debits (`orchardcore-bank-debits`) on ACH Origination (`orchardcore-ach-origination`) | A bank file, then a cleared or returned payment |
| Work that uses the hours | Tickets and Time Tracker (`orchardcore-tickets`, `orchardcore-time-tracker`) | Billable time |
| A site for the client | Tenant Hierarchy (`orchardcore-tenant-hierarchy`) | A child tenant that belongs to the account |

## Features to Enable

| To | Enable |
|---|---|
| Write and sign proposals | `CrestApps.OrchardCore.Proposals` (brings Agreements, Agreement Billing, Invoicing with Estimates and Recurring, Signatures, Waivers) |
| Remind clients who haven't signed | `CrestApps.OrchardCore.FollowUps` |
| Remind about money owed, send receipts | `CrestApps.OrchardCore.Transactions.Notification`, `CrestApps.OrchardCore.Transactions.Receipts` |
| Let clients pay online and keep a card | `CrestApps.OrchardCore.Checkout` with a payment provider |
| Let clients pay from a bank account | `CrestApps.OrchardCore.Checkout.BankDebits` |
| Let the client's people sign in and manage its billing | `CrestApps.OrchardCore.Accounts.Members` |
| Take requests and count their time | `CrestApps.OrchardCore.Tickets`, `CrestApps.OrchardCore.Tickets.Portal`, Time Tracker |
| Automate it | `OrchardCore.Workflows`, `OrchardCore.Workflows.Timers`, `OrchardCore.Notifications`, `OrchardCore.Email` |
| Run a site for each client | `CrestApps.OrchardCore.TenantHierarchy.Platform` in the Default tenant |

The Default tenant can't be the parent of client sites. Run the business in a tenant of its own and make it a parent before you set up the workflows.

## Set It Up in This Order

1. **Money basics**: a payment term (`PaymentTerms` step), then `InvoicingSettings` and `TransactionReminderSettings` in the `Settings` step.
2. **The master agreement**: a waiver document (`WaiverDocuments` step) that allows signing for someone else, named in `ProposalSettings.MasterAgreementDocumentId`.
3. **An agreement type per plan** (`AgreementTypes` step).
4. **How agreements are collected**: `AgreementBillingSettings`.
5. **Bank debits**, when used: the bank account and its ACH originator, then the `BankDebitSettings` step. Never keep account numbers in a recipe.
6. **Desks and their time** (`TimeTracker`, then `TicketDesks`): an internal desk for the team's tasks and one for clients, each with a Time Tracker stage.
7. **The workflows**.

A blank site also needs a site theme (**Design > Themes**) and a ticket type clients may submit (`CustomerSubmittable` in the settings of its `TicketPart`).

A plan with five hours a month, renewed for a year at 3 percent more:

```json
{
  "steps": [
    {
      "name": "AgreementTypes",
      "AgreementTypes": [
        {
          "Name": "Standard",
          "Kind": "RecurringService",
          "TermMonths": 12,
          "RoundingMinutes": 15,
          "Currency": "USD",
          "Entitlements": [
            { "Name": "Included hours", "Kind": "Hours", "Amount": 300, "Period": "Month", "OverageRate": 150 }
          ],
          "Additions": [
            { "Description": "Standard plan", "Quantity": 1, "UnitPrice": 800, "Frequency": "Month", "Timing": "Advance", "ProRata": "Daily" }
          ],
          "CoverageRules": [ { "Include": true } ],
          "RenewalPolicy": { "AutoRenew": true, "UpliftPercent": 3, "TermMonths": 12 }
        }
      ]
    },
    {
      "name": "Settings",
      "AgreementBillingSettings": {
        "DefaultCollectionMode": "AutoPay",
        "SendInvoices": false,
        "CreditUnusedDays": true
      }
    }
  ]
}
```

`Amount` of an `Hours` entitlement is in minutes. Without a coverage rule the hours are never used; the type's page doesn't show the rules, so set them in the recipe or on each agreement's **Coverage** card. For a plan signed again each term use `"ByProposal": true` instead of `"AutoRenew": true`.

## Example Workflows

The **Contract to cash workflows** recipe (`ContractToCashWorkflows`, **Tools > Recipes**) enables what it needs and adds five workflows, turned off, plus **Wait until the next morning**, which the waiting ones run and which must stay on.

| Workflow | Starts on | Does |
|---|---|---|
| Set up a client whose proposal was signed | **Proposal Converted** | Opens an onboarding ticket, creates the client's child tenant, notifies |
| Chase a missing payment method | **Agreement Payment Setup Missing** | Checks three mornings, then e-mails the client and opens a ticket |
| Suspend an agreement that stays overdue | **Agreement Overdue** | After seven mornings suspends the agreement and the client's site; resumes them when **Agreement Payments Current** says it was paid |
| Tell the client before an agreement ends | **Agreement Expiring** | An e-mail and a ticket |
| Offer more at 80 percent | **Agreement Threshold Reached** | An e-mail to the client |

Rules for workflows like these:

- Before acting on something told days ago, ask with **Check Agreement Payments** (`CheckAgreementPaymentsTask`, reads only).
- **Agreement Payments Current** also starts when an invoice was voided, credited or written off. Only `IsPaid` `true` means money.
- Events tell of changes, so agreements already overdue when a workflow is turned on start nothing.
- **Agreement Overdue** covers invoices of the agreement's billing only. For the proposal's first invoice use **Invoice Overdue**.
- An owner reference for the tenant tasks is a content item: `{{ Workflow.Input.Client | replace: 'Account:', 'Content:' }}`.
- **Notify User** needs the user name in capitals: `{{ "admin" | upcase }}`.
- A workflow anyone can start acts for the site in the agreement tasks. Check a secret before them.

## Before the First Client

Have an attorney review the consent text, the master agreement and proposal terms, the payment authorization texts, automatic renewal notices, and suspension and late fees. Confirm with the bank the entry classes, limits, clearing time, re-presentment, notices of change and a test file. The built-in texts are drafts.
