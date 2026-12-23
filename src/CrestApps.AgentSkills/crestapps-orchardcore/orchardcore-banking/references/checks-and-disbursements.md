# Checks, Disbursements and Direct Deposit

Reference for the Checks (`CrestApps.OrchardCore.Banking.Checks`), Disbursements (`CrestApps.OrchardCore.Banking.Disbursements`) and Direct Deposit (`CrestApps.OrchardCore.Banking.DirectDeposit`) features. Namespaces: `CrestApps.OrchardCore.Banking.Checks.*` and `CrestApps.OrchardCore.Banking.Disbursements.*`.

## Check layouts

A `CheckLayout` (named catalog entry, matched by id then name in recipes):

| Field | Notes |
|---|---|
| `Stock` | `Blank` (prints payer, bank and check line) or `PrePrinted`. |
| `Form` | `CheckOnTop`, `CheckInMiddle`, `CheckOnBottom` (one check and two vouchers per letter sheet) or `ThreePerPage`. |
| `Fields` | Dictionary keyed by `CheckFieldNames` (`Date`, `Payee`, `PayeeAddress`, `Amount`, `AmountInWords`, `Memo`, `Number`, `Payer`, `Bank`, `Signature`, `SecondSignature`) of `X`, `Y`, `Width`, `FontSize` (default 10), `Hidden`, in points from the top left of the check. |
| `OffsetX`, `OffsetY` | Calibration in points (at most 72 either way). |
| `PrintMicr`, `MicrCountry` (`US`), `UseAuxiliaryOnUs` (business format, default `true`), `MicrFontSize` (12), `MicrSymbolCharacters` (`ABCD`) | The check line. |
| `PayerName`, `PayerAddress` | Printed on blank stock; the address uses the Addresses editor. |
| `SecondSignatureAbove` | Amount above which a second signature line prints. |
| `HasSignature`, `HasSecondSignature`, `HasMicrFont` | Whether the files are stored (PNG/JPEG up to 1 MB, TrueType up to 2 MB) in the encrypted store under `App_Data/Sites/{tenant}/Checks`. |

The editor's **Check designer** draws the check at 612 by 264 points and posts the same `Fields[i]` inputs as **Exact positions**, so the form works without its script.

```json
{
  "steps": [
    {
      "name": "CheckLayouts",
      "Layouts": [
        {
          "Name": "Contoso paychecks",
          "Stock": "Blank",
          "Form": "CheckOnTop",
          "PrintMicr": false,
          "PayerName": "Contoso Ltd",
          "SecondSignatureAbove": 10000,
          "Fields": {
            "Date": { "X": 460, "Y": 40, "Width": 110, "FontSize": 10 },
            "Amount": { "X": 470, "Y": 80, "Width": 100, "FontSize": 11 }
          }
        }
      ]
    }
  ]
}
```

## The check register

`CheckRecord`: `BankAccountId` (a business account), `BankAccountName`, `Number`, `Numbering`, `Payee` (`PartyRef`), `PayeeName`, `PayeeAddress`, `Amount`, `Currency` (the account's), `CheckDate` (`DateOnly`), `Memo`, `SourceKind`, `SourceId`, `AccessScope`, `Status`, the dates of each change (`VoidedOn` in the business's calendar, `ClearedOn`, `ClearedFrom`), `ReissuedById`/`ReissueOfId`, `PrintRunId`, `IsSpoiled`/`SpoiledForId` (a misprinted sheet), `IsHistorical`, `Properties`. It never holds an account number. The newer fields are document properties only: older checks read as `Numbering` `Next` with no void date, and no migration is needed.

| From | To (`CheckStatuses.Transitions`) |
|---|---|
| `Queued` | `Printed` (only by a print run, which numbers it), `Voided` |
| `Issued` | `Printed`, `Voided`, `Reissued` |
| `Printed` | `Voided`, `StopPayment`, `Cleared`, `Reissued`, `Stale` |
| `StopPayment`, `Stale` | `Voided`, `Reissued`, `Cleared` |
| `Reissued` | `Cleared` (flagged **Paid after reissue**) |
| `Voided`, `Cleared` | none (`UnclearAsync` returns a cleared check to `ClearedFrom`, `Printed` for one cleared before that was kept) |

### Numbering and print runs

`CheckIssueRequest.Numbering` (`CheckNumbering`, kept on the check):

| Value | Means |
|---|---|
| `Next` (default) | The next number of the account's series (`Checks:{bankAccountId}`, from 1001), skipping numbers hand-written checks took. `Issued` until it prints. **Next numbers** sets the series when new stock is loaded. |
| `AtPrint` | Pre-printed stock with its own numbers: `Queued` with `Number` 0 until a print run numbers it. |
| `Handwritten` | A check already written, with `CheckIssueRequest.Number` (refused when the account already has it): recorded `Printed`, never printed or reprinted by the site. |

A print run of queued checks: `ValidatePrintRunAsync(checks, firstNumber)` (all queued, not history, one bank account, no number of the run already used), `ICheckPrinter.PrintAsync(layout, checks, printRunId, firstNumber)` prints them with their sheets' numbers without saving, then `ConfirmPrintRunAsync(CheckPrintRunRequest)` (`Checks` in print order, `FirstNumber`, `MisprintedCheckIds`, `PrintRunId`) saves each as `Printed` with its sheet's number, keeps each misprinted sheet's number as a new voided spoiled check (no `SourceId`, change kind `Spoiled`) while its check stays queued, and moves the series past the run. It returns `CheckPrintRunResult` (`Printed`, `Spoiled`, `Errors`), saves nothing when it refuses, and holds the lock `CheckService.NumbersLockKey(bankAccountId)` (a second confirmation waits up to 10 seconds, then is refused). **Print queued checks** (`banking/checks/print-run`) lists an account's queued checks with its default layout and next number; **Continue** shows **Download the checks** and **Record as printed** with the misprinted sheets ticked.

### ICheckService

`IssueAsync(CheckIssueRequest)`, `UpdateAsync(check, CheckDetails, reason)`, `GetNextNumberAsync`, `SetNextNumberAsync`, `ValidatePrintRunAsync`, `ConfirmPrintRunAsync`, `MarkPrintedAsync(checks, printRunId)` (issued checks), `MarkReprintedAsync` (a check the site printed, with a reason), `VoidAsync(check, reason)` (today, or the check date when it is later) and `VoidAsync(check, reason, voidedOn)` (returns a `CheckResult`; a date before the check date is refused), `ReissueAsync` (new check dated today in the site time zone), `StopPaymentAsync`, `MarkClearedAsync(check, clearedOn)` and `ClearAsync` (returns a `CheckResult`), `UnclearAsync(check, reason)`, `MarkStaleAsync`, `MarkStaleChecksAsync(ageInDays)`. Issuing refuses an account another party owns, a closed or failed account, an account that is not checking or savings, another currency and a non-positive amount; an account without numbers is fine. Historical checks are never printed or reissued.

`UpdateAsync` edits a check that hasn't printed (`CheckStatuses.CanEdit`: `Queued` or `Issued`, not history, not spoiled): `CheckDetails` holds `Payee`, `PayeeName`, `PayeeAddress`, `Amount` (rounded to the currency), `CheckDate`, `Memo` and `Properties` (`null` keeps the check's). The bank account, number, numbering and source never change: void and write a new check. The **Edit** action (`banking/checks/edit/{id}`) builds the check's editor (`IDisplayManager<CheckRecord>`, `isNew: false`) on a copy, so a refused edit changes nothing; with Audit Trail on it records **Check edited** with the values before and after.

Printing returns one PDF (`Cache-Control: no-store`) for the whole print run. The check line of every check is laid out before anything is drawn, and the account number is read once per bank account per run as an audited Banking reveal. The bulk actions are **Print with the account's default layout** and **Print with** a layout's name; **Reprint** asks for the layout and a reason.

### Taking part in writing and changing checks

Every `IssueAsync` (from **Write a check**, from a module that pays by check such as Payroll, and from a reissue) goes through the `ICheckWriteHandler`s (`AddCheckWriteHandler<T>()`, or derive from `CheckWriteHandlerBase`):

1. `WritingAsync(CheckWritingContext)` runs before Banking checks the request: change `context.Request` (its `SourceKind`, `SourceId`, `AccessScope`, amount, `Properties`) or `Refuse(error)`. `context.ReissueOf` is the check a reissue replaces. Do nothing here that can't be undone.
2. Banking checks and saves the check; `Request.Properties` are copied to the check (a reissue carries the replaced check's).
3. `WrittenAsync(CheckWrittenContext)` runs after the save, in the same unit of work and before the observers: post the payment to your books. An exception fails the request.

A replayed idempotent request (same `SourceKind`, `SourceId` and `IdempotencyKey`) returns the existing check and asks no handler. **Write a check** is built from `DisplayDriver<CheckRecord>`s (`isNew: true`): your driver validates its fields, keeps them in `Properties` (`check.Put(...)`) and may set `Payee`, `SourceKind`, `SourceId` and `AccessScope`; a draft with a source kind the user may not manage is forbidden.

```csharp
using CrestApps.OrchardCore.Banking.Checks.Models;
using CrestApps.OrchardCore.Banking.Checks.Services;

public sealed class ExpenseLinesCheckWriteHandler : CheckWriteHandlerBase
{
    private readonly IExpenseLedger _ledger;

    public ExpenseLinesCheckWriteHandler(IExpenseLedger ledger)
    {
        _ledger = ledger;
    }

    public override Task WritingAsync(CheckWritingContext context, CancellationToken cancellationToken = default)
    {
        var request = context.Request;

        // Leave the checks of other modules, such as paychecks, alone.
        if (!string.IsNullOrEmpty(request.SourceKind) && request.SourceKind != "WrittenCheck")
        {
            return Task.CompletedTask;
        }

        if (context.ReissueOf is null && _ledger.IsClosed(request.CheckDate))
        {
            context.Refuse("The books are closed for that date.");
        }

        request.SourceKind = "WrittenCheck";

        return Task.CompletedTask;
    }

    // A reissue moves the existing entry to the new check instead of posting again.
    public override Task WrittenAsync(CheckWrittenContext context, CancellationToken cancellationToken = default)
        => context.Request.SourceKind == "WrittenCheck"
            ? _ledger.PostAsync(context.Check, context.ReissueOf, cancellationToken)
            : Task.CompletedTask;
}

// services.AddCheckWriteHandler<ExpenseLinesCheckWriteHandler>();
```

Before a void, reissue, clear, un-clear or edit is saved, `CheckService` asks every `ICheckChangeHandler` (`AddCheckChangeHandler<T>()`, `ChangingAsync(CheckChangingContext)`: `Check` as it is, `Kind`, `NewStatus`, `VoidedOn`, `ClearedOn`, `Reason`, and for `Updated` the new `Details`). `Refuse(error)` stops it: nothing is saved, no observer is told, and the error comes back in the `CheckResult`. This is where the paid module reverses its payment on the void date or refuses a date in a closed period. `ICheckObserver`s are told after the save (`CheckChange.VoidedOn`, `ClearedOn`, and `PreviousDetails` for an edit).

The United States check line (`UnitedStatesCheckMicrFormat`): amount field positions 1 to 12 blank; account number ending at 15 with the on-us symbol at 14; routing number between transit symbols at 43 and 33; on a business check the check number (six digits or more) between on-us symbols from 45. Other countries register `ICheckMicrFormat` with `AddCheckMicrFormat<T>()`; other languages of the amount line register `IAmountInWords` with `AddAmountInWords<T>()`.

```json
{
  "steps": [
    {
      "name": "CheckRegister",
      "Checks": [
        {
          "BankAccountId": "contosooperating0001",
          "BankAccountName": "Contoso operating account",
          "Number": 1001,
          "PayeeName": "Sam Rivera",
          "Amount": 1520.35,
          "Currency": "USD",
          "CheckDate": "2026-10-16",
          "Memo": "Pay 2026-10-16",
          "Status": "Cleared",
          "ClearedOn": "2026-10-20"
        }
      ]
    }
  ]
}
```

### Positive pay

The **Checks: positive pay file** recipe (`ChecksPositivePay`) enables Checks and `OrchardCore.DataPipelines` and adds a draft pipeline that reads the `CheckRegister` data set rows changed since the last successful run (**Read only new rows** on `ModifiedUtc`), leaving out `Queued` checks (no number yet), and writes a CSV. Publish it under **Tools > Data pipelines**, add the bank's SFTP or web API step, and schedule it from a workflow timer. A fixed-width bank layout is an `IDataFileFormat`.

## Disbursements

`Disbursement` (collection `Disbursements`, `DisbursementIndex`, never an account number, no amount in the index): `Payee`, `PayeeName`, `PayeeAddress`, `IsBusinessPayee`, `Amount`, `Currency`, `Method` (open string; `DisbursementsConstants.Methods` has `Ach`, `Check`, `Manual`, `Provider`), `Provider`, `SourceBankAccountId`, `DestinationBankAccountId`, `SourceKind`, `SourceId`, `AccessScope`, `Memo`, `IdempotencyKey`, `IsPrenote`, `Status`, `BatchId`, `EffectiveDate`, `TraceNumber`, `CheckId`, `FailureCode`, `FailureReason`, `IsHistorical`.

| From | To (`DisbursementStatuses.Transitions`) |
|---|---|
| `Pending` | `Batched`, `Submitted`, `Settled`, `Failed`, `Canceled` |
| `Batched` | `Pending`, `Submitted`, `Settled`, `Failed`, `Canceled` |
| `Submitted` | `Settled`, `Returned`, `Failed`, `Canceled` |
| `Settled` | `Returned`, `Reversed` |
| `Returned`, `Failed`, `Canceled`, `Reversed` | none |

`DisbursementBatch` status: `Open`, `Releasing`, `Released`, `Settled`, `Canceled`.

### IDisbursementService

| Member | Does |
|---|---|
| `CreateAsync(DisbursementRequest)` | Records one, or returns the existing one for the key (`DisbursementResult.AlreadyExisted`). Default key `SourceKind:SourceId:Method:DestinationBankAccountId`. Same key with different payee, amount, currency, method or destination is refused. A distributed lock per key. |
| `CancelAsync(disbursement, reason)` | Cancels a pending one. |
| `CreateBatchAsync(provider, ids, effectiveDate[, entryDescription])` | Batches pending disbursements of the provider's method, one source account, currency, source kind and access scope; returns `(Batch, Problems)`. Arrival date can't be in the past. The provider checks the batch too: a bank file needs an ACH originator that is on and an arrival date that is a banking day. |
| `ReleaseBatchAsync(batch)` | Saves `Releasing`, calls the provider, stores the file encrypted (purpose `Disbursements.Files`), keeps trace numbers and check ids. A refusal reopens; a throw leaves `Releasing`. |
| `ReopenReleasingBatchAsync(batch, reason)` | After checking with the provider. |
| `CancelBatchAsync`, `SettleBatchAsync`, `SettleReleasedBatchesAsync(ageInDays)` | Cancel an open batch; mark paid; settle every released batch past its age. A batch paid by a bank file waits until the file is marked sent, and disbursements a return names stay submitted until someone answers it. |
| `CheckSettleAsync(batch)` | Why the batch can't be recorded as paid yet, or `null`. |
| `RejectBatchAsync(batch, reason)` | Fails the disbursements of a batch whose bank file the bank refused or that was never sent. |
| `MarkSettledAsync`, `MarkClosedAsync(disbursement, status, code, reason)` | Move one disbursement. |

```csharp
using CrestApps.OrchardCore.Banking.Disbursements;
using CrestApps.OrchardCore.Banking.Disbursements.Models;
using CrestApps.OrchardCore.Banking.Disbursements.Services;
using CrestApps.OrchardCore.Parties.Models;

public sealed class VendorPayoutSender
{
    private readonly IDisbursementService _disbursements;

    public VendorPayoutSender(IDisbursementService disbursements)
    {
        _disbursements = disbursements;
    }

    public async Task<DisbursementResult> SendAsync(string payoutId, string vendorAccountId, string vendorBankAccountId, string fundingAccountId, decimal amount, DateOnly payOn)
    {
        var result = await _disbursements.CreateAsync(new DisbursementRequest
        {
            Payee = new PartyRef("Account", vendorAccountId),
            PayeeName = "Northwind Traders",
            IsBusinessPayee = true,
            Amount = amount,
            Currency = "USD",
            Method = DisbursementsConstants.Methods.Ach,
            SourceBankAccountId = fundingAccountId,
            DestinationBankAccountId = vendorBankAccountId,
            SourceKind = "VendorPayout",
            SourceId = payoutId,
            AccessScope = vendorAccountId,
            EffectiveDate = payOn,
            IdempotencyKey = $"vendor-payout:{payoutId}",
        });

        // result.Errors says why it was refused; result.AlreadyExisted on a retry.
        return result;
    }
}
```

### Providers

| Provider (`Name`) | Display name | Method | Feature | Does |
|---|---|---|---|---|
| `Nacha` | Bank file (ACH) | `Ach` | Direct Deposit | Nacha file: PPD batch for people, CCD for businesses, prenotes (codes 23 and 33), optional offset debit, entry hashes, trace numbers, file id modifier per day, blocks of ten. USD only. Each account number read once per file as an audited reveal. The file is made and recorded by ACH Origination. |
| `PlaidTransfer` | Plaid Transfer (ACH) | `Ach` | Plaid Transfer | Sends each disbursement through Plaid instead of a file; see [plaid.md](plaid.md). |
| `Check` | Printed check | `Check` | Disbursements, when Checks is on | One check per disbursement, dated the effective date. Cleared settles, voided or stopped cancels, reissue moves it to the new check. |
| `Manual` | Paid outside the system | `Manual` | Disbursements | Releasing records them settled. |
| `PlaidTransfer` | Plaid Transfer (ACH) | `Ach` | Plaid Transfer (`CrestApps.OrchardCore.Plaid.Transfer`) | One Plaid credit transfer per disbursement from the Plaid Ledger, `ppd` for people and `ccd` for businesses, the disbursement id as the idempotency key and the transfer id as the trace number. USD only, no prenotes. Settles, returns and fails disbursements from Plaid's transfer events (see [plaid.md](plaid.md#plaid-transfer)). |

Several providers may send one method: the disbursement records `Ach`, and the provider is picked when it is batched (**Batch to send by** a provider). The method filter and the disbursement editor then list **ACH** once. Add your own with `AddDisbursementProvider<T>()` (see [banking-extensions.md](banking-extensions.md)).

### Direct Deposit details

- The values the bank gave to send files are an ACH originator of the business's account (**Banking > ACH originators**, `AchOriginatorProfiles` step). `NachaOriginSettings` kept on the account by an earlier version or recipe moves there by itself.
- **Prenotes**: **Check with > Test entry (prenote)** (`NachaPrenoteVerifier`) records a zero-amount disbursement (`IsPrenote`, source kind `Prenote`) from the first business account with an ACH originator that is on and moves the account to `VerificationSent`. A settled batch without return verifies it; a return fails it (`NachaPrenoteObserver`).
- **Return and change files**: **Import a return file** on **Banking > Disbursement batches**, or **Banking > ACH returns**, imports through ACH Origination (needs `ManageAchReturns`; see [ach-origination.md](ach-origination.md)).
- **Read a disbursement batch file** (`ReadDisbursementBatchFile`, with Data Pipelines on): the bank files that wait to be sent, for an SFTP, FTP or web API destination that is the bank's own final address. Connect it straight to the step that sends. The publisher needs `ManageDisbursements`, `TransmitAchFiles` and `DownloadAchFiles`, and must be allowed every disbursement of a batch. Each file is taken first (**Being sent**) and marked sent when the run succeeds and a step recorded its upload. When a run fails, its files stay **Being sent** until someone asks the bank; the publisher is notified (`AchFileUnconfirmed`). Files e-mailed, zipped or saved to the media library are not known to be at the bank.

```json
{
  "steps": [
    {
      "name": "Disbursements",
      "Disbursements": [
        {
          "IdempotencyKey": "legacy:2026-10-16:0001",
          "PayeeName": "Avery Lee",
          "Amount": 2450.12,
          "Currency": "USD",
          "Method": "Ach",
          "Provider": "Nacha",
          "SourceKind": "PayStatement",
          "SourceId": "legacystatement0001",
          "Status": "Settled",
          "EffectiveDate": "2026-10-16",
          "TraceNumber": "021000020000001"
        }
      ]
    }
  ]
}
```

## Who sees which checks and disbursements

`ISourceAccess` (`CrestApps.OrchardCore.SourceAccess`, register with `AddSourceAccess<T>()`) returns, for a user and a `SourceAccessLevel` (`View` or `Manage`), `SourceAccessScope.All`, `SourceAccessScope.None` or `SourceAccessScope.Of(scopes)` for one `SourceKind`. `ISourceAccessService` applies every source access to the lists (a condition on the index `AccessKey`), data sets, deployment exports and each action by id (not found otherwise). A batch is shown only when all its disbursements are allowed. Records written by hand, and source kinds without a source access, are visible to anyone the permissions allow. Payroll registers one for `PayStatement` and `PayrollGarnishment`.

## Workflow event inputs

- **Bank Account Changed / Status Changed**: `BankAccountId`, `Name`, `OwnerKind`, `OwnerId`, `Status`, `PreviousStatus`, `Reason`, `Changes`, `Actor`. A reveal starts neither.
- **Check events** (Check issued also for a queued or recorded check, Check edited, Check printed also for each check of a print run, Check voided also for a spoiled sheet with `Change` = `Spoiled`, Check cleared, Check uncleared...): `CheckId`, `Number`, `BankAccountId`, `PayeeName`, `Amount`, `Currency`, `CheckDate`, `SourceKind`, `SourceId`, `Status`, `Change` (`Reprinted` on a reprint), `ReplacedById`, `Reason`, `Actor`, `VoidedOn`, `ClearedOn` (`yyyy-MM-dd`).
- **Disbursement events**: `DisbursementId`, `PayeeName`, `Amount`, `Currency`, `Method`, `Status`, `Change`, `SourceKind`, `SourceId`, `BatchId`, `TraceNumber`, `FailureCode`, `FailureReason`, `IsPrenote`, `EffectiveDate`, `Actor`.
- **Batch events**: `BatchId`, `Provider`, `SourceBankAccountId`, `SourceBankAccountName`, `EffectiveDate`, `Count`, `TotalAmount`, `Currency`, `Status`, `PreviousStatus`, `SourceKind`, `AccessScope`, `FileName`, `ProviderReference`, `Change`, `Reason`, `Settled`, `Actor`.
- **Disbursement returns applied**: `Returned`, `Problems` (a count), `ProblemMessages` (the first 100), `Actor`. Also starts for a returns file that has only problems.

Audit Trail categories **Banking** (account added, changed, number changed, status changed, removed, number shown) and the Disbursements events record masked numbers only.
