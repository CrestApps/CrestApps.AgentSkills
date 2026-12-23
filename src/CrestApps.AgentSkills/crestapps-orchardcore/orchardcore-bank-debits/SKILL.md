---
name: orchardcore-bank-debits
description: Skill for the CrestApps Orchard Core Bank Debits feature of Banking (CrestApps.OrchardCore.Banking.BankDebits) and Pay by Bank Account (CrestApps.OrchardCore.Checkout.BankDebits), collecting US dollars by ACH debit. Covers BankDebit and its statuses, IBankDebitService, IBankDebitSource, IBankDebitObserver, verified accounts checked by two small deposits, signed payment authorizations, Make a bank file, clearing time, returns and re-presentment, corrected account numbers, the payer's bank accounts page, invoices and automatic charges paid from a bank account, refunds, the BankDebitSettings recipe and deployment step, permissions, the data set and workflow activities. Use this skill when requests mention ACH debit, eCheck, pay from a bank account, micro-deposits, direct debit of invoices, NSF or returned payments. Strong matches include BankDebitRequest, BankDebitFailure, SmallDeposits, MaxRepresentments, ManageBankDebits and CreateBankDebitBatchTask.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Bank Debits

## Collect Money From Customers' Bank Accounts

You are an Orchard Core expert. Generate accurate setup, recipes and code for CrestApps Bank Debits. One debit is made per payment, only from a verified US account and within an active payment authorization, and goes to the business's own bank in ACH files the site records.

### Guidelines

- Install `CrestApps.OrchardCore.Banking` and `CrestApps.OrchardCore.Checkout.BankDebits` in the web/startup project. Reference `CrestApps.OrchardCore.Banking.Abstractions` from your module.
- Set up an ACH originator with debit limits first (`orchardcore-ach-origination`), and have the authorization texts reviewed (`orchardcore-payment-authorizations`).
- Tell the user to confirm the entry classes, limits, clearing time, re-presentment and a test file with their bank, and the texts with an attorney. No bank has accepted a debit file of this feature yet.
- A debit is on its way for as long as nobody handles it: make a file and import returns every banking day.
- A module that asks for debits registers an `IBankDebitSource` for its records. Without one its debits wait forever.
- `CreateAsync` saves the session: call it outside a unit of work you still need.
- All recipe JSON must be wrapped in `{ "steps": [...] }`. All C# classes must use the `sealed` modifier, except View Models.

### Features

| Feature | ID | Depends on |
|---|---|---|
| Bank Debits (category Finance) | `CrestApps.OrchardCore.Banking.BankDebits` | Direct Deposit (which brings ACH Origination and Disbursements), Payment Authorizations |
| Pay by Bank Account (category Commerce) | `CrestApps.OrchardCore.Checkout.BankDebits` | Checkout, Bank Debits, Transactions |

## Settings, Recipe and Deployment

**Settings > Bank debits** (group `bank-debits`). The `BankDebitSettings` step and the **Bank debit settings** deployment step carry them. No debit or bank account is exported.

```json
{
  "steps": [
    { "name": "Feature", "enable": [ "CrestApps.OrchardCore.Checkout.BankDebits" ], "disable": [] },
    {
      "name": "BankDebitSettings",
      "ClearingDays": 5,
      "MaxRepresentments": 2,
      "RepresentmentDelayDays": 2,
      "MaxAmount": 5000,
      "EntryDescription": "PAYMENT",
      "KeepAuthorizationAfterCorrection": false,
      "CheckTries": 3,
      "CheckDays": 14,
      "MaxChecksPerAccount": 3
    }
  ]
}
```

| Setting | Range |
|---|---|
| `ClearingDays` | 2 to 60 banking days after the money moved until a debit counts as paid |
| `MaxRepresentments`, `RepresentmentDelayDays` | 0 to 2 times, 0 to 30 banking days, for missing funds only |
| `MaxAmount` | Above zero, or `null` for no limit besides the originator's |
| `EntryDescription` | 10 letters, digits or spaces at most, not `RETRY PYMT` or `REVERSAL` |
| `KeepAuthorizationAfterCorrection` | Whether an authorization goes on after the payer's bank corrected the number (only for notices the site fetched itself) |
| `CheckTries`, `CheckDays`, `MaxChecksPerAccount` | 1 to 5 tries, 1 to 60 days, 1 to 10 checks of one number in 30 days |

## Pages and Permissions

| Page | Permission |
|---|---|
| **Banking > Bank debits** (filter **Needs a person**, **Make a bank file**, **Cancel the debit**, **Record as reviewed**) | `ViewBankDebits`; `ManageBankDebits` for the actions |
| **Settings > Bank debits** | `ManageBankDebits` |
| **Banking > ACH files** and **ACH returns** | The ACH Origination permissions (`TransmitAchFiles`, `DownloadAchFiles`, `ManageAchReturns`) |
| The payer's page `account/billing/{kind}/{id}/bank-accounts` (**Your bank accounts**, **Account bank accounts**) | Checkout's `ManageOwnPaymentMethods`, for a party whose billing the user manages |

## The Life of a Debit

| Status | Means |
|---|---|
| `Created` | Waits for a bank file |
| `Batched` | In a file that wasn't sent |
| `Transmitted` | The file was sent |
| `Settling` | The money moved; the bank can still return it |
| `Cleared` | Counts as paid, after the clearing time |
| `Returned` | Ended without the money, also after it cleared |
| `Canceled` | Ended before it was presented |

Each day: **Banking > Bank debits > Make a bank file**, then send it from **ACH files** and choose **Mark sent**, then import the bank's returns under **ACH returns**. A file takes the oldest debits, 1,000 at most, within the originator's limits. The account, authorization and what is owed are checked again when the file is made and before it leaves.

| Return | What happens |
|---|---|
| R01, R09 (missing funds) | Presented again, at most twice within 180 days |
| R02, R03, R04 and others (account can't be debited) | The debit ends and the account becomes `Failed` |
| R05, R07, R10, R11, R29 (not authorized) | The debit ends, its authorization is revoked, and a person is asked to look |
| After it cleared | Never presented again; what it paid is owed again |

## Ask for a Debit From Your Module

```csharp
var result = await bankDebitService.CreateAsync(new BankDebitRequest
{
    IdempotencyKey = $"my-module:{record.ItemId}",
    Payer = payer,
    AccountOwners = [payer],
    Amount = 125.50m,
    Currency = "USD",
    BankAccountId = account.ItemId,
    MethodReference = savedPaymentMethodId,
    Source = new RecordRef("MyRecord", record.ItemId),
}, cancellationToken);
```

- The same key gives the same debit, and one record has one open debit at a time. `result.IsBusy` means try again; otherwise `Errors` and `Failure` (`InsufficientFunds`, `AccountUnusable`, `AuthorizationRevoked`, `AuthorizationMismatch`, `NoLongerOwed`, `Other`) say what would help. `CheckAsync` asks without making one.
- A debit needs a **Verified** US dollar checking or savings account of an `AccountOwners` party, an active authorization that covers the amount, day and record for this `MethodReference`, and the last digits the payer signed for.
- The entry class is `CCD` for a business's account and `WEB` for a consumer's.

```csharp
using CrestApps.OrchardCore.Banking.BankDebits.Models;
using CrestApps.OrchardCore.Banking.BankDebits.Services;

public sealed class MyRecordDebitSource : IBankDebitSource
{
    private readonly IMyRecordStore _records;

    public MyRecordDebitSource(IMyRecordStore records)
    {
        _records = records;
    }

    public string SourceKind => "MyRecord";

    // 0 when nothing is owed any more; null when nobody can tell now, so the debit waits.
    public Task<decimal?> GetOwedAsync(BankDebit debit, CancellationToken cancellationToken = default)
        => _records.GetOwedAsync(debit.Source.Id, cancellationToken);
}

// Startup: services.AddBankDebitSource<MyRecordDebitSource>();
```

When less is owed than the debit takes, it ends with `NoLongerOwed`: a debit is never made smaller. `AddBankDebitObserver<T>()` hears every change and is called again when it throws, so accept a change twice.

## Verify an Account With Two Small Deposits

The `SmallDeposits` verifier sends two deposits below one dollar by Direct Deposit; the holder enters the amounts. They leave only when someone batches the pending disbursements (**Banking > Disbursements**, **Batch to send by Bank file (ACH)**), releases the batch and sends its ACH file. After the last wrong try the account is `Failed`. Deposits to an account of a party of the kind `Account` go in a CCD batch until its owner says whose it is, so the bank must accept CCD credits. Plaid (`orchardcore-banking`) verifies at once instead.

## Pay by Bank Account in Checkout

- Adds the **Bank account** method (provider key `BankDebit`) to US dollar balances such as invoices, also for automatic charges.
- The payer adds an account, verifies it, chooses **Allow payments** and signs the authorization. Only then is it a saved payment method.
- The payment is *processing* until the debit clears; nothing else is charged for the same balance. A return makes it failed, or *returned* with a payment issue when it had cleared.
- A refund is an ACH credit to the same account in the next disbursement file. It is refused before the debit cleared and after someone changed the account's numbers. A consumer's bank can still return the debit about 60 days later.
- When staff set the account to **Unverified** to check it again, its payment method is suspended: debits wait and nothing has to be signed again. Other numbers mean a new payment method id and a new authorization.
- The **Bank account checks** task (hourly) records a payment issue when a debit waits a week for its account.

## Workflows, Data and Audit

| Activity (category Banking) | Notes |
|---|---|
| **Bank Debit Created**, **Bank Debit Transmitted**, **Bank Debit Cleared**, **Bank Debit Returned** | Input `DebitId`, `Status`, `PayerKind`, `PayerId`, `PayerName`, `Amount`, `Currency`, `Description`, `SourceKind`, `SourceId`, `AuthorizationId`, `AccountLastFour`, `TraceNumber`, `FileId`, `ReturnCode`, `Failure`, `NeedsReview`, `Actor` |
| **Create Bank Debit Batch** (`CreateBankDebitBatchTask`) | `OriginatorId`; outcomes `Done`, `Nothing`, `Failed`; output `BankDebitBatch`. It makes the file; a person still sends it |

The **Bank debits** data set reports them. Audit Trail records the changes.

## Troubleshooting

| Symptom | Check |
|---|---|
| A debit keeps waiting | `WaitingReason` on its page: the period's charges are used up, the authorization doesn't cover the file's day, the account is being checked, or no source answers. |
| `AuthorizationMismatch` | The authorization shows other last digits than the account. Revoke it and request one for the right account. |
| Customers never get the small deposits | The disbursement batch wasn't released, or its ACH file wasn't sent and marked sent. |
| The Bank account method is missing | The balance isn't in US dollars, or the payer has no verified, authorized account. |
| Nobody sees the bank accounts page | Grant **Manage the saved payment methods of the parties you pay for** to Authenticated on a site where Checkout was already on. |

Related skills: `orchardcore-ach-origination`, `orchardcore-banking`, `orchardcore-payment-authorizations`, `orchardcore-checkout`, `orchardcore-transactions`, `orchardcore-invoicing`, `orchardcore-agreement-billing`. The whole path is in [contract-to-cash.md](../orchardcore-proposals/references/contract-to-cash.md).
