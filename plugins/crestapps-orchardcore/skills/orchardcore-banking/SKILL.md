---
name: orchardcore-banking
description: Skill for the CrestApps Orchard Core Banking module (Bank Accounts, Checks, Disbursements, Direct Deposit) and the Plaid module. Covers bank accounts of every kind with protected or optional numbers, verification and the audited reveal, IBankAccountService and its extension points, check layouts with the MICR line, the check register, numbering, print runs, check write and change handlers, positive pay, disbursements recorded once by an idempotency key and released in batches, ACH bank files and prenotes, ISourceAccess, Plaid Link and Plaid Transfer, recipe and deployment steps, data sets, workflows and permissions. Use this skill when requests mention bank accounts, paying by check or direct deposit, payouts or Plaid in CrestApps. Strong matches include BankAccount, IBankAccountService, ICheckService, ICheckWriteHandler, IDisbursementService, NachaPrenoteVerifier, IPlaidClient and PlaidSettings.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Banking

## Bank Accounts, Checks, Disbursements, ACH and Plaid

You are an Orchard Core expert. Generate accurate setup, recipes and extension code for the CrestApps Banking module, the building block every module that sends money by bank uses (Payroll net pay and garnishments, Marketplace payouts). It keeps one protected record per bank account, prints checks, records money sent out once and releases it in batches through a provider, and makes, records and reconciles ACH bank files. The Plaid module links a person's bank so the account is saved with the bank's own numbers and verified at once.

### Guidelines

- Install `CrestApps.OrchardCore.Banking` (and `CrestApps.OrchardCore.Plaid` when needed) in the web/startup project. Reference `CrestApps.OrchardCore.Banking.Abstractions` (models, contracts, `Add*` registration helpers) or `CrestApps.OrchardCore.Banking.Core` from your own module, never the module project. A module that needs Plaid references `CrestApps.OrchardCore.Plaid.Abstractions`.
- A module that books a check's payment adds a `DisplayDriver<CheckRecord>` for its fields and an `ICheckWriteHandler`, and refuses or follows voids, clears and edits with an `ICheckChangeHandler`; it needs no page of its own.
- Write account numbers and statuses only through `IBankAccountService` (`ApplyNumbers`, `TrySetStatus`, `ChangeStatusAsync`, `ApplyLink`). A new routing or account number a person enters always moves the account back to `Unverified`. Before money goes to an account ask `CanReceivePayments()`, not the status: it is also `false` while `NeedsCheckBeforePayout` is set.
- `IBankAccountService`, `ICheckService` and `IDisbursementService` check no permission: authorize the user first.
- Never log, return or store an account number in clear text. `RevealAccountNumberAsync` is the only read, and it is always recorded.
- Send money through `IDisbursementService.CreateAsync` with a stable `IdempotencyKey`; never write a `Disbursement` directly. One key is one attempt: after a failure, cancel, return or reversal, a new attempt needs a new key.
- A module that writes checks or disbursements for its own records registers an `ISourceAccess` for its `SourceKind` so people only see and act on what the source allows.
- No MICR font ships: a site uploads a MICR E-13B TrueType font it is licensed to use before a layout with **Print the check line** prints.
- Payroll pays net pay and garnishments through these features; see `orchardcore-payroll`. Parties (`PartyRef`) come from `orchardcore-teams`.
- All recipe JSON must be wrapped in `{ "steps": [...] }`. All C# classes must use the `sealed` modifier, except View Models.

### Features

| Feature | ID | Depends on |
|---|---|---|
| Bank Accounts | `CrestApps.OrchardCore.Banking` | CrestApps Resources |
| Checks | `CrestApps.OrchardCore.Banking.Checks` | Bank Accounts, Addresses |
| Disbursements | `CrestApps.OrchardCore.Banking.Disbursements` | Bank Accounts |
| ACH Origination | `CrestApps.OrchardCore.Banking.AchOrigination` | Bank Accounts (see `orchardcore-ach-origination`) |
| Direct Deposit | `CrestApps.OrchardCore.Banking.DirectDeposit` | Disbursements, ACH Origination |
| Bank Debits | `CrestApps.OrchardCore.Banking.BankDebits` | Direct Deposit, Payment Authorizations (see `orchardcore-bank-debits`) |
| Plaid Bank Account Linking | `CrestApps.OrchardCore.Plaid` | Bank Accounts, `OrchardCore.Secrets`, Provider Webhook Inbox (`CrestApps.OrchardCore.ContactCenter.ProviderInbox`, `WebhooksConstants.Feature.ProviderInbox`) |
| Plaid Transfer | `CrestApps.OrchardCore.Plaid.Transfer` | Plaid Bank Account Linking, Disbursements |

All are in the Finance category. Optional integrations light up when their feature is on: Audit Trail, Workflows, Recipes, Deployment, CrestApps Recipes (step schemas), Data Pipelines Core (data sets) and Data Pipelines (the **Read a disbursement batch file** step).

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.Banking",
        "CrestApps.OrchardCore.Banking.Checks",
        "CrestApps.OrchardCore.Banking.Disbursements",
        "CrestApps.OrchardCore.Banking.DirectDeposit"
      ],
      "disable": []
    }
  ]
}
```

## The Bank Account

A `BankAccount` (`CrestApps.OrchardCore.Banking.Models`) is a YesSql document in the `Banking` collection with `BankAccountIndex` (name, owner kind and id, status, country, currency, created; never a number).

| Field | Notes |
|---|---|
| `Name` | Listed name, such as "Payroll funding". |
| `Owner` | `PartyRef(Kind, Id)`: a staff member, user, account or any party kind. Empty for the business's own accounts. |
| `HolderName`, `BankName` | Name on the account; the bank's name. |
| `Kind` | `Checking`, `Savings`, `CreditCard`, `LineOfCredit`, `Cash` or `Other` (stored as numbers, so existing values keep their meaning). `BankAccountKinds.IsDeposit(kind)` is true for checking and savings only: ACH files send from and to deposit accounts only, and checks are drawn only on them (`BankAccountKinds.CanDrawChecks`). The other kinds name accounts a business keeps books for, such as a credit card or petty cash. |
| `Country`, `Currency` | ISO codes. The country picks the routing validator. |
| `RoutingNumber` | No spaces or dashes. |
| `AccountNumber` | A `ProtectedValue` (purpose `Banking.AccountNumber`) with at most the last four characters as a hint (`••••6789`). |
| `AccountNumberLastFour` | The last one to four characters of a number the site doesn't hold (an account imported from a system that knew only them). Only identifies the account; nothing is paid or printed from it. `ApplyNumbers` with a full number clears it; `BankAccountNumbers.Masked` and `LastDigits` show either one. |
| `Status`, `StatusChangedUtc`, `StatusReason`, `VerifiedUtc`, `VerificationMethod` | Verification state. |
| `NeedsCheckBeforePayout`, `Corrections` | Set when a notice of change someone imported by hand corrected the number; the last digits before each correction. |
| `Properties` | Other features' settings, such as `BankAccountCheckSettings`. |

Status moves follow `BankAccountStatuses.Transitions`: `Unverified`, `VerificationSent`, `Verified`, `Failed` move among each other; `Closed` is final.

Numbers are required for a payee's account (one with an `Owner`) and on a person's own account page. One of the business's own accounts may be saved without them, known by its last four digits or by nothing, until something needs them: printing the check line on blank stock (`CheckPrinter` refuses and names the account), a bank file, or a disbursement from or to it (`IDisbursementService.CreateAsync` refuses). Checks can still be issued on it, queued for pre-printed stock or recorded as written by hand.

### IBankAccountService

| Member | Does |
|---|---|
| `ApplyNumbers(account, routing, account)` | Validates for the country, normalizes, protects. Blank keeps the stored value. Returns refused numbers. |
| `ApplyCorrection(account, routing, account, kind)` | Writes a correction the account's own bank sent; the status stays. Never use it for typed numbers. |
| `HasNumbers(account, routing, account)` | Compares numbers with the stored ones without revealing them. |
| `TrySetStatus` / `ChangeStatusAsync` | Moves the status when the table allows (the second also saves). |
| `StartVerificationAsync(account, verifierName)` | Runs an `IBankAccountVerifier` and saves the returned status. |
| `RevealAccountNumberAsync(account, reason)` | Reads the full number, logs who and why (never the number), tells observers. Only for users with `RevealBankAccountNumbers` or a payment file. |
| `GetUsagesAsync(account)` | Why other records point to it. An account in use can't be deleted; close it instead. |
| `ApplyLink(account, providerName, result)` | Applies a link provider's result (numbers, kind, bank name, status). |
| `Verifiers`, `LinkProviders` | What the enabled features registered. |

`IBankAccountManager` stores accounts and lists them by owner (`ListByOwnersAsync`).

### Extension points

| Contract | Register with | Use |
|---|---|---|
| `IBankRoutingValidator` | `AddBankRoutingValidator<T>()` | Number rules of one country (US ABA 3-7-1 check digit is built in; other countries default to up to 34 letters and digits). |
| `IBankAccountVerifier` | `AddBankAccountVerifier<T>()` | A **Check with** button (Direct Deposit adds **Test entry (prenote)**, Bank Debits two small deposits). |
| `IBankAccountLinkProvider` | `AddBankAccountLinkProvider<T>()` | Link a bank in the browser (Plaid). |
| `IBankAccountObserver` | `AddBankAccountObserver<T>()` | After each save or reveal (`Created`, `Updated`, `NumberChanged`, `StatusChanged`, `Deleted`, `NumberRevealed`). Never gets the number. |
| `IBankAccountUsage` | `AddBankAccountUsage<T>()` | Blocks deletion of an account your records use. |

Code samples for a verifier, a usage, an observer, a disbursement provider, a check voucher source and a source access are in [references/banking-extensions.md](references/banking-extensions.md).

## Checks, Disbursements and Direct Deposit

- **Checks** keeps `CheckLayout`s (stock, form, field positions in points, calibration, MICR settings, payer, signatures) and a register of `CheckRecord`s. A check is numbered from the account's series `Checks:{bankAccountId}` (`CheckNumbering.Next`, starting at 1001), at print for pre-printed stock (`AtPrint`: `Queued` with number 0 until a print run numbers it), or recorded as written by hand (`Handwritten`, with its own number, `Printed` and never printed by the site). `ICheckService` issues, edits a check waiting to print (`UpdateAsync`), runs print runs, prints, reprints, voids on a date, reissues, stops, clears, un-clears and marks stale. Every issue passes through the `ICheckWriteHandler`s, and every void, reissue, clear, un-clear and edit through the `ICheckChangeHandler`s, which may refuse it. Signature images and the MICR font live in an encrypted tenant file store, never in the media library. A business account's default layout is its **Checks** card (`BankAccountCheckSettings.DefaultLayoutId`).
- **Disbursements** records a `Disbursement` once per idempotency key (`IDisbursementService.CreateAsync`), batches pending ones by provider, source account, currency, source kind and scope (`CreateBatchAsync`), and releases them (`ReleaseBatchAsync`). Built-in providers: **Printed check** (`Check`, when Checks is on) and **Paid outside the system** (`Manual`).
- **ACH Origination** keeps ACH originators (**Banking > ACH originators**), records every bank file, guards against sending one twice, and matches the bank's returns and notices of change. The file and return services, `AchFileStatus`, the extension points and the ACH library are in `orchardcore-ach-origination`.
- **Direct Deposit** adds the **Bank file (ACH)** provider (`Nacha`, method `Ach`, US dollars only) on top of it, the prenote verifier and the **Read a disbursement batch file** pipeline step (`ReadDisbursementBatchFile`).

Statuses, numbering and print runs, write and change handlers, layouts, the MICR line, providers, batches, returns and the full workflow input lists are in [references/checks-and-disbursements.md](references/checks-and-disbursements.md).

## Plaid

Plaid is Banking's first link provider, and a tenant's one Plaid setup that other modules share (a bank transaction feed, for example) through `CrestApps.OrchardCore.Plaid.Abstractions`: `IPlaidClient` (calls with the tenant's credentials, including `/accounts/get`, `/transactions/sync` and `/item/webhook/update`), `IPlaidLinkSite` (link token requests with this tenant's webhook URL), `IPlaidWebhookHandler` (`AddPlaidWebhookHandler<T>()`, every verified webhook) and `IPlaidCredentialsProvider` (`AddPlaidCredentialsProvider<T>()`, keys from the host). Settings (`PlaidSettings`: `Environment` `Sandbox` or `Production`, `ClientId`, `SecretName`) hold only the name of an Orchard secret. Setup, the link flow, tokenized account numbers, the signed webhook, Plaid Transfer, the shared seams and the CSP entries are in [references/plaid.md](references/plaid.md).

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "OrchardCore.Secrets",
        "CrestApps.OrchardCore.Plaid",
        "CrestApps.OrchardCore.Banking.DirectDeposit",
        "CrestApps.OrchardCore.Plaid.Transfer"
      ],
      "disable": []
    },
    { "name": "Secrets", "Secrets": [ { "Name": "Plaid.Secret", "Store": "Database" } ] },
    {
      "name": "Settings",
      "PlaidSettings": { "Environment": "Sandbox", "ClientId": "your-client-id", "SecretName": "Plaid.Secret" },
      "PlaidTransferSettings": { "SameDayAch": false, "SendToAccountsEnteredByNumber": true, "MaxDaysEarly": 3, "LedgerId": null }
    }
  ]
}
```

## Admin Menu

| Location | Feature | Permission |
|---|---|---|
| **Banking > Bank accounts** | Bank Accounts | `ManageBankAccounts` |
| **Banking > My bank accounts** | Bank Accounts | `ManageOwnBankAccounts` |
| **Banking > Checks** (register, **Write a check**, **Print queued checks**, **Next numbers**) | Checks | `ViewCheckRegister` (actions `ManageChecks`) |
| **Banking > Check layouts** | Checks | `ManageCheckLayouts` |
| **Banking > Disbursements** | Disbursements | `ViewDisbursements` (actions `ManageDisbursements`) |
| **Banking > Disbursement batches** (release, mark paid, cancel, **Show its ACH file**, **Import a return file**, **Reopen after checking**) | Disbursements | `ManageDisbursements` |
| **Banking > ACH files**, **ACH returns** | ACH Origination | `ViewAchFiles` |
| **Banking > ACH originators**, **Settings > Banking** | ACH Origination | `ManageAchOriginators` |
| **Banking > Bank debits**, **Settings > Bank debits** | Bank Debits | `ViewBankDebits`, `ManageBankDebits` |
| **Settings > Plaid** | Plaid | `ManagePlaidSettings` |

The Plaid secret itself is added under **Tools > Security > Secrets**.

## Permissions

| Permission | Feature | Notes |
|---|---|---|
| `ManageBankAccounts` | Bank Accounts | Every account; full numbers stay hidden. Implies `ManageOwnBankAccounts`. |
| `ManageOwnBankAccounts` | Bank Accounts | One's own accounts (owned by the user or a party the user is); no status, no reveal. |
| `RevealBankAccountNumbers` | Bank Accounts | Security critical. Every reveal is an Audit Trail event. |
| `ManageCheckLayouts` | Checks | Security critical. |
| `ManageChecks` | Checks | Security critical. Write, edit before print, print and print runs, reprint, void, reissue, stop, clear, mark not cleared, next numbers. Implies `ViewCheckRegister`. |
| `ViewCheckRegister` | Checks | The register and the Check register data set. |
| `ManageDisbursements` | Disbursements | Security critical. Record, batch, release, mark paid. Implies `ViewDisbursements`. |
| `ViewDisbursements` | Disbursements | The list and the Disbursements data set. |
| `ManageAchOriginators` | ACH Origination | Originators and **Settings > Banking**. |
| `TransmitAchFiles` | ACH Origination | Send a file, or record what the bank did with it. |
| `DownloadAchFiles` | ACH Origination | Security critical: files hold full account numbers. |
| `ManageAchReturns` | ACH Origination | Import and settle returns. |
| `ViewAchFiles` | ACH Origination | Files and returns; implied by the four above. |
| `ManagePlaidSettings` | Plaid | Security critical. |

Administrators get all of them by default.

## Recipes and Deployment

| Step | Entries | Deployment step | Notes |
|---|---|---|---|
| `BankAccounts` | `Accounts` | **Bank accounts** (`IncludeSensitiveData` writes numbers; needs `RevealBankAccountNumbers`, each number recorded as a reveal) | Matched by `ItemId`. Numbers are read in clear text and protected with the importing site's keys. A status is kept only with numbers. `Properties` carry `BankAccountCheckSettings`. |
| `AchOriginatorProfiles` | `Originators` | **ACH originators** | Matched by id then name; import `BankAccounts` first. |
| `CheckLayouts` | `Layouts` | **Check layouts** | Matched by id then name; files are not exported. |
| `CheckRegister` | `Checks` | **Check register** (opt-in, needs `ViewCheckRegister`) | Imported checks are history (`IsHistorical`) with their `Numbering`, `VoidedOn` and `IsSpoiled`; an existing bank account and number is skipped; a `Queued` check is refused. |
| `Disbursements` | `Disbursements` | **Disbursements** (opt-in, needs `ViewDisbursements`) | History only; an existing idempotency key is skipped. No account number is written. |

```json
{
  "steps": [
    {
      "name": "BankAccounts",
      "Accounts": [
        {
          "ItemId": "4hs2m8q1c7v3x9b5n0k6j4w2tr",
          "Name": "Payroll funding",
          "HolderName": "Contoso Ltd",
          "Kind": "Checking",
          "Country": "US",
          "Currency": "USD",
          "BankName": "First Bank",
          "RoutingNumber": "021000021",
          "AccountNumber": "123456789",
          "Status": "Verified"
        },
        {
          "Name": "Avery's pay account",
          "OwnerKind": "Staff",
          "OwnerId": "staffmember0001",
          "HolderName": "Avery Lee",
          "Kind": "Checking",
          "Country": "US",
          "Currency": "USD",
          "RoutingNumber": "021000021",
          "AccountNumber": "000123456789",
          "Status": "Verified"
        }
      ]
    },
    {
      "name": "AchOriginatorProfiles",
      "Originators": [
        {
          "Name": "Contoso payroll",
          "IsEnabled": true,
          "BankAccountId": "4hs2m8q1c7v3x9b5n0k6j4w2tr",
          "ImmediateOrigin": "1123456789",
          "ImmediateOriginName": "CONTOSO INC",
          "CompanyName": "CONTOSO INC",
          "CompanyIdentification": "1123456789",
          "CompanyEntryDescription": "PAYROLL"
        }
      ]
    }
  ]
}
```

`PlaidSettings` and `PlaidTransferSettings` travel in Orchard's `Settings` step (deployment steps **Plaid settings**, which names the secret but never holds it, and **Plaid Transfer settings**); with CrestApps Recipes on, `PlaidSettingsSchema` and `PlaidTransferSettingsSchema` describe them. More step samples (layouts, register, disbursements) and the **Checks: positive pay file** recipe (`ChecksPositivePay`) are in [references/checks-and-disbursements.md](references/checks-and-disbursements.md).

## Data Sets

With Data Pipelines Core on:

| Data source | Data set | Permission | Notes |
|---|---|---|---|
| `Banking` | `BankAccounts` | `ManageBankAccounts` | Last digits only; numbers are never columns. |
| `Checks` | `CheckRegister` | `ViewCheckRegister` | Date column is the indexed `ModifiedUtc`; restricted by source access; numbering, spoiled flag and void date columns. Feeds positive pay (queued checks left out). |
| `Disbursements` | `Disbursements` | `ViewDisbursements` | Restricted by source access; no account number. |

## Workflow Activities

| Feature | Events | Tasks |
|---|---|---|
| Bank Accounts | Bank Account Changed, Bank Account Status Changed (setting **Status**) | none |
| Checks | Check issued, Check edited, Check printed, Check voided, Check stop payment, Check reissued, Check stale, Check cleared, Check uncleared | **Mark Stale Checks** (`AgeInDays`, default 180; output `StaleChecks`) |
| ACH Origination | ACH File Transmitted, ACH Return Received, ACH Notice of Change Received | **Apply ACH Returns** |
| Disbursements | Disbursement created, added to batch, removed from batch, submitted, settled, returned, failed, canceled, reversed; Disbursement batch created, released, reopened, canceled, settled; Disbursement returns applied | **Settle Disbursement Batches** (`AgeInDays`, default 3; output `SettledDisbursements`) |

Nothing marks checks stale or settles batches by itself: schedule **Mark Stale Checks** and **Settle Disbursement Batches** from a Timer Event once a day. No event input carries an account number.

## Troubleshooting

| Symptom | Check |
|---|---|
| Disbursement refused for a bank file | The payee account is not `Verified`, has no numbers, or has another currency; the source account is not a business account (empty `Owner`) or is closed. |
| "The key was already used" | The idempotency key's disbursement failed, was cancelled, returned or reversed: use a new key for a new attempt. |
| Batch stuck in `Releasing` | The provider threw. Check with the bank, then **Reopen after checking** on **Banking > Disbursement batches**. |
| Disbursement refused for a business account | It is not a checking or savings account, or it has no routing and account numbers yet. |
| A layout refuses to print | **Print the check line** is on and no MICR font is uploaded, the account has no routing or account number, or a number doesn't fit the check line. |
| Can't write a check on an account | The account is a credit card, line of credit, cash or other kind (checks need checking or savings), closed or failed, or owned by another party. |
| A void, clear or edit is refused with a message | An `ICheckChangeHandler` of the module the check pays refused it (a closed accounting period, a bill that would be overpaid). |
| A queued check has no number | By design: pre-printed stock numbers it at **Print queued checks**; positive pay leaves it out until then. |
| Account can't be deleted | An `IBankAccountUsage` (checks, disbursements, Payroll) points to it; close it. |
| ACH file refused | No ACH originator that is on for the account, an arrival date that isn't a banking day, a limit of the originator, or an account number over 17 characters. |
| A batch paid by bank file won't settle | Its ACH file isn't marked sent, or a return names one of its payments and nobody answered it. |
| Plaid button missing | Plaid settings not configured (`IsAvailableAsync` false), or the secret has no value for the environment. |
| Plaid Link doesn't open | The site's CSP blocks `https://cdn.plaid.com` (scripts) or `https://*.plaid.com` (frames). |
| No **Batch to send by Plaid Transfer (ACH)** | The Plaid Transfer feature is off. Payroll's net pay disbursements also need Direct Deposit on. |
| Plaid Transfer release refused: "wasn't linked through Plaid" | Only a tokenized account keeps its Plaid item after linking, so most payee accounts need **Pay accounts entered by number** on (and Plaid's account migration enabled). |
| Plaid Transfer release refused before the arrival date | Plaid sends at once, so a batch can't be released more than `MaxDaysEarly` days before its arrival date; a date in the past is refused too. |
| Plaid Transfer refuses a batch with a test entry | Prenotes go only in bank files; batch them by **Bank file (ACH)**. Plaid Transfer also pays United States dollars only. |
| Plaid Transfer disbursements stay `Submitted` | The Transfer webhook isn't set in the Plaid dashboard (the 30-minute task still catches up), or Plaid has no keys on the site, so the event sync does nothing. |
