---
name: orchardcore-banking
description: Skill for the CrestApps Orchard Core Banking module (Bank Accounts, Checks, Disbursements, Direct Deposit) and the Plaid module (Plaid Link, Plaid Transfer). Covers bank accounts with protected or optional numbers, verification and the audited reveal, IBankAccountService and its extension points, check layouts with the MICR line, the check register, numbering, print runs, editing before print, void dates, check write and change handlers, voucher sections, positive pay, disbursements recorded once by an idempotency key and released in batches, Nacha ACH files, prenotes, return files, ACH sent through Plaid Transfer, ISourceAccess, Plaid Link and the shared Plaid seams, recipe and deployment steps, data sets, workflows and permissions. Use this skill when requests mention bank accounts, paying by check or direct deposit, ACH files, payouts or Plaid in CrestApps. Strong matches include BankAccount, IBankAccountService, ICheckService, IDisbursementService, IPlaidClient, PlaidSettings and PlaidTransferSettings.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Banking

## Bank Accounts, Checks, Disbursements, Direct Deposit and Plaid

You are an Orchard Core expert. Generate accurate setup, recipes and extension code for the CrestApps Banking module, the building block every module that sends money by bank uses (Payroll net pay and garnishments, Marketplace payouts). It keeps one protected record per bank account, prints checks, records money sent out once and releases it in batches through a provider, and writes ACH bank files. The Plaid module links a person's bank so the account is saved with the bank's own numbers and verified at once, and its **Plaid Transfer** feature sends ACH batches straight to each payee's bank instead of a file.

### Guidelines

- Install `CrestApps.OrchardCore.Banking` (and `CrestApps.OrchardCore.Plaid` when needed) in the web/startup project. Reference `CrestApps.OrchardCore.Banking.Abstractions` (models, contracts, `Add*` registration helpers) or `CrestApps.OrchardCore.Banking.Core` from your own module, never the module project. A module that needs Plaid references `CrestApps.OrchardCore.Plaid.Abstractions`.
- A module that books a check's payment adds a `DisplayDriver<CheckRecord>` for its fields and an `ICheckWriteHandler`, and refuses or follows voids, clears and edits with an `ICheckChangeHandler`; it needs no page of its own.
- Write account numbers and statuses only through `IBankAccountService` (`ApplyNumbers`, `TrySetStatus`, `ChangeStatusAsync`, `ApplyLink`). A new routing or account number always moves the account back to `Unverified`; only a `Verified` account receives payments (`CanReceivePayments()`).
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
| Direct Deposit | `CrestApps.OrchardCore.Banking.DirectDeposit` | Disbursements |
| Plaid Bank Account Linking | `CrestApps.OrchardCore.Plaid` | Bank Accounts, `OrchardCore.Secrets`, Provider Webhook Inbox (`CrestApps.OrchardCore.ContactCenter.ProviderInbox`, `WebhooksConstants.Feature.ProviderInbox`) |
| Plaid Transfer | `CrestApps.OrchardCore.Plaid.Transfer` (`PlaidConstants.Features.Transfer`) | Plaid Bank Account Linking, Disbursements |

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
| `Properties` | Other features' settings, such as `NachaOriginSettings`. |

Status moves follow `BankAccountStatuses.Transitions`: `Unverified`, `VerificationSent`, `Verified`, `Failed` move among each other; `Closed` is final.

Numbers are required for a payee's account (one with an `Owner`) and on a person's own account page. One of the business's own accounts may be saved without them, known by its last four digits or by nothing, until something needs them: printing the check line on blank stock (`CheckPrinter` refuses and names the account), a bank file, or a disbursement from or to it (`IDisbursementService.CreateAsync` refuses). Checks can still be issued on it, queued for pre-printed stock or recorded as written by hand.

### IBankAccountService

| Member | Does |
|---|---|
| `ApplyNumbers(account, routing, account)` | Validates for the country, normalizes, protects. Blank keeps the stored value. Returns refused numbers. |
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
| `IBankAccountVerifier` | `AddBankAccountVerifier<T>()` | A **Check with** button (Direct Deposit adds **Test entry (prenote)**). |
| `IBankAccountLinkProvider` | `AddBankAccountLinkProvider<T>()` | Link a bank in the browser (Plaid). |
| `IBankAccountObserver` | `AddBankAccountObserver<T>()` | After each save or reveal (`Created`, `Updated`, `NumberChanged`, `StatusChanged`, `Deleted`, `NumberRevealed`). Never gets the number. |
| `IBankAccountUsage` | `AddBankAccountUsage<T>()` | Blocks deletion of an account your records use. |

Code samples for a verifier, a usage, an observer, a disbursement provider, a check voucher source and a source access are in [references/banking-extensions.md](references/banking-extensions.md).

## Checks, Disbursements and Direct Deposit

- **Checks** keeps `CheckLayout`s (stock, form, field positions in points, calibration, MICR settings, payer, signatures) and a register of `CheckRecord`s. A check is numbered from the account's series `Checks:{bankAccountId}` (`CheckNumbering.Next`, starting at 1001), at print for pre-printed stock (`AtPrint`: `Queued` with number 0 until a print run numbers it), or recorded as written by hand (`Handwritten`, with its own number, `Printed` and never printed by the site). `ICheckService` issues, edits a check waiting to print (`UpdateAsync`), runs print runs, prints, reprints, voids on a date, reissues, stops, clears, un-clears and marks stale. Every issue passes through the `ICheckWriteHandler`s, and every void, reissue, clear, un-clear and edit through the `ICheckChangeHandler`s, which may refuse it. Signature images and the MICR font live in an encrypted tenant file store, never in the media library. A business account's default layout is its **Checks** card (`BankAccountCheckSettings.DefaultLayoutId`).
- **Disbursements** records a `Disbursement` once per idempotency key (`IDisbursementService.CreateAsync`), batches pending ones by provider, source account, currency, source kind and scope (`CreateBatchAsync`), and releases them (`ReleaseBatchAsync`). Built-in providers: **Printed check** (`Check`, when Checks is on) and **Paid outside the system** (`Manual`).
- **Direct Deposit** adds the **Bank file (ACH)** provider (`Nacha`, method `Ach`, US dollars only), the `NachaOriginSettings` card (**Bank File (ACH)**) on the business's bank account, the prenote verifier, the return and change file import, and the **Read a disbursement batch file** pipeline step (`ReadDisbursementBatchFile`).
- **Plaid Transfer** adds a second ACH provider, **Plaid Transfer (ACH)** (`PlaidTransfer`, `PlaidConstants.TransferProviderName`, method `Ach`): a disbursement records only the method, and the provider is picked when it is batched (**Batch to send by Plaid Transfer (ACH)** on **Banking > Disbursements**), so a module that writes ACH disbursements, such as Payroll, changes nothing. Releasing sends one Plaid credit transfer per disbursement; settlements and returns come back on Plaid's webhook and every 30 minutes. When several providers send ACH, the method filters show **ACH** once. See [references/plaid.md](references/plaid.md#plaid-transfer).

Statuses, numbering and print runs, write and change handlers, layouts, the MICR line, providers, batches, returns and the full workflow input lists are in [references/checks-and-disbursements.md](references/checks-and-disbursements.md).

## Plaid

Plaid is Banking's first link provider, and a tenant's one Plaid setup that other modules share (a bank transaction feed, for example) through `CrestApps.OrchardCore.Plaid.Abstractions`: `IPlaidClient` (calls with the tenant's credentials, including `/accounts/get`, `/transactions/sync` and `/item/webhook/update`), `IPlaidLinkSite` (link token requests with this tenant's webhook URL), `IPlaidWebhookHandler` (`AddPlaidWebhookHandler<T>()`, every verified webhook) and `IPlaidCredentialsProvider` (`AddPlaidCredentialsProvider<T>()`, keys from the host). Settings (`PlaidSettings`: `Environment` `Sandbox` or `Production`, `ClientId`, `SecretName`) hold only the name of an Orchard secret. Setup, the link flow, tokenized account numbers, the signed webhook, the shared seams, Plaid Transfer and the CSP entries are in [references/plaid.md](references/plaid.md).

**Plaid Transfer** (`CrestApps.OrchardCore.Plaid.Transfer`) sends ACH disbursements from the Plaid Ledger instead of a bank file. Its **Transfer** card on **Settings > Plaid** stores `PlaidTransferSettings`: `SameDayAch`, `SendToAccountsEnteredByNumber` (**Pay accounts entered by number**, through Plaid's `/transfer/migrate_account`, which Plaid enables on request), `MaxDaysEarly` (0 to 10, default 3) and `LedgerId` (empty for the default ledger). Set the Transfer webhook in the Plaid dashboard to the tenant's webhook URL shown on **Settings > Plaid**. Payroll writes its net pay disbursements only while Banking's **Direct Deposit** is on, so paying staff through Plaid Transfer needs both features.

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
| **Banking > Bank Accounts** | Bank Accounts | `ManageBankAccounts` |
| **Banking > My Bank Accounts** | Bank Accounts | `ManageOwnBankAccounts` |
| **Banking > Checks** (register, **Write a check**, **Print queued checks**, **Next numbers**) | Checks | `ViewCheckRegister` (actions `ManageChecks`) |
| **Banking > Check Layouts** | Checks | `ManageCheckLayouts` |
| **Banking > Disbursements** | Disbursements | `ViewDisbursements` (actions `ManageDisbursements`) |
| **Banking > Disbursement Batches** (release, download, mark paid, cancel, **Import a return file**, **Reopen after checking**) | Disbursements | `ManageDisbursements` |
| **Settings > Plaid** (cards **Credentials**, **Webhook**, **Connection Test**, and **Transfer** with Plaid Transfer) | Plaid | `ManagePlaidSettings` |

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
| `ManageDisbursements` | Disbursements | Security critical. Record, batch, release, return files. Implies `ViewDisbursements`. |
| `ViewDisbursements` | Disbursements | The list and the Disbursements data set. |
| `ManagePlaidSettings` | Plaid | Security critical. |

Administrators get all of them by default.

## Recipes and Deployment

| Step | Entries | Deployment step | Notes |
|---|---|---|---|
| `BankAccounts` | `Accounts` | **Bank Accounts** (`IncludeSensitiveData` writes numbers; needs `RevealBankAccountNumbers`, each number recorded as a reveal) | Matched by `ItemId`. Numbers are read in clear text and protected with the importing site's keys. A status is kept only with numbers. `Properties` carry `BankAccountCheckSettings`. |
| `CheckLayouts` | `Layouts` | **Check Layouts** | Matched by id then name; files are not exported. |
| `CheckRegister` | `Checks` | **Check Register** (opt-in, needs `ViewCheckRegister`) | Imported checks are history (`IsHistorical`) with their `Numbering`, `VoidedOn` and `IsSpoiled`; an existing bank account and number is skipped; a `Queued` check is refused. |
| `Disbursements` | `Disbursements` | **Disbursements** (opt-in, needs `ViewDisbursements`) | History only; an existing idempotency key is skipped. No account number is written. |

```json
{
  "steps": [
    {
      "name": "BankAccounts",
      "Accounts": [
        {
          "Name": "Payroll funding",
          "HolderName": "Contoso Ltd",
          "Kind": "Checking",
          "Country": "US",
          "Currency": "USD",
          "BankName": "First Bank",
          "RoutingNumber": "021000021",
          "AccountNumber": "123456789",
          "Status": "Verified",
          "Properties": {
            "NachaOriginSettings": {
              "Enabled": true,
              "ImmediateDestination": "021000021",
              "ImmediateDestinationName": "FIRST BANK",
              "ImmediateOrigin": "1123456789",
              "ImmediateOriginName": "CONTOSO INC",
              "CompanyName": "CONTOSO INC",
              "CompanyIdentification": "1123456789",
              "CompanyEntryDescription": "PAYROLL",
              "IncludeOffset": false
            }
          }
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
    }
  ]
}
```

`PlaidSettings` and `PlaidTransferSettings` travel in Orchard's `Settings` step; with CrestApps Recipes on, `PlaidSettingsSchema` and `PlaidTransferSettingsSchema` describe them. More step samples (layouts, register, disbursements) and the **Checks: positive pay file** recipe (`ChecksPositivePay`) are in [references/checks-and-disbursements.md](references/checks-and-disbursements.md).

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
| Checks | Check Issued, Check Edited, Check Printed, Check Voided, Check Stop Payment, Check Reissued, Check Stale, Check Cleared, Check Uncleared | **Mark Stale Checks** (`AgeInDays`, default 180; output `StaleChecks`) |
| Disbursements | Disbursement Created, Added to Batch, Removed from Batch, Submitted, Settled, Returned, Failed, Canceled, Reversed; Disbursement Batch Created, Released, Reopened, Canceled, Settled; Disbursement Returns Applied | **Settle Disbursement Batches** (`AgeInDays`, default 3; output `SettledDisbursements`) |

Banking has no background task: schedule **Mark Stale Checks** and **Settle Disbursement Batches** from a Timer Event once a day for checks and bank files. Batches sent by Plaid Transfer settle on their own: the **Plaid transfer events** background task (`PlaidTransferEventSyncBackgroundTask`, every 30 minutes) and Plaid's `TRANSFER: TRANSFER_EVENTS_UPDATE` webhook mark each disbursement settled, returned, failed or canceled, which starts the usual Disbursement events. No event input carries an account number.

## Troubleshooting

| Symptom | Check |
|---|---|
| Disbursement refused for a bank file | The payee account is not `Verified`, has no numbers, or has another currency; the source account is not a business account (empty `Owner`) or is closed. |
| "The key was already used" | The idempotency key's disbursement failed, was cancelled, returned or reversed: use a new key for a new attempt. |
| Batch stuck in `Releasing` | The provider threw. Check with the bank, then **Reopen after checking** on **Banking > Disbursement Batches**. |
| Disbursement refused for a business account | It is not a checking or savings account, or it has no routing and account numbers yet. |
| A layout refuses to print | **Print the check line** is on and no MICR font is uploaded, the account has no routing or account number, or a number doesn't fit the check line. |
| Can't write a check on an account | The account is a credit card, line of credit, cash or other kind (checks need checking or savings), closed or failed, or owned by another party. |
| A void, clear or edit is refused with a message | An `ICheckChangeHandler` of the module the check pays refused it (a closed accounting period, a bill that would be overpaid). |
| A queued check has no number | By design: pre-printed stock numbers it at **Print queued checks**; positive pay leaves it out until then. |
| Account can't be deleted | An `IBankAccountUsage` (checks, disbursements, Payroll) points to it; close it. |
| ACH file refused | No company entry description, an account number over 17 characters, or an arrival date in the past. |
| Plaid button missing | Plaid settings not configured (`IsAvailableAsync` false), or the secret has no value for the environment. |
| Plaid Link doesn't open | The site's CSP blocks `https://cdn.plaid.com` (scripts) or `https://*.plaid.com` (frames). |
| No **Batch to send by Plaid Transfer (ACH)** | The Plaid Transfer feature is off. Payroll's net pay disbursements also need Direct Deposit on. |
| Plaid Transfer release refused: "wasn't linked through Plaid" | Only a tokenized account keeps its Plaid item after linking, so most payee accounts need **Pay accounts entered by number** on (and Plaid's account migration enabled). |
| Plaid Transfer release refused before the arrival date | Plaid sends at once, so a batch can't be released more than `MaxDaysEarly` days before its arrival date; a date in the past is refused too. |
| Plaid Transfer refuses a batch with a test entry | Prenotes go only in bank files; batch them by **Bank file (ACH)**. Plaid Transfer also pays United States dollars only. |
| Plaid Transfer disbursements stay `Submitted` | The Transfer webhook isn't set in the Plaid dashboard (the 30-minute task still catches up), or Plaid has no keys on the site, so the event sync does nothing. |
