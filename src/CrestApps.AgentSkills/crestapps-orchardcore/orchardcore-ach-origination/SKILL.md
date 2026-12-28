---
name: orchardcore-ach-origination
description: Skill for the CrestApps Orchard Core ACH Origination feature of Banking (CrestApps.OrchardCore.Banking.AchOrigination) and the ACH library (AddAchCore), sending and collecting US dollars by ACH bank file. Covers ACH originators and the AchOriginatorProfiles recipe and deployment step, IAchFileService, AchFileStatus and sending a file only once, IAchReturnService with returns, dishonored returns and notices of change, the extension points AddAchEntryHandler, AddAchOriginationObserver and AddAchFileTransport, permissions, the ACH return rates report, workflow activities, and writing or reading Nacha files. Use this skill when requests mention ACH files, Nacha, trace numbers, return codes, notices of change, bank file delivery or return rates in CrestApps. Strong matches include AchOriginatorProfile, AchFileCreateRequest, IAchEntryHandler, IAchFileTransport, IAchFileWriter, AchReturnCodes, IBankingCalendar, TransmitAchFiles and ApplyAchReturnsTask.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core ACH Origination

## Send and Collect Money by ACH Bank File

You are an Orchard Core expert. Generate accurate setup, recipes and extension code for CrestApps ACH Origination, what every module goes through to send or collect US dollars by ACH bank file. It keeps the originator values the bank gave the business, makes and records each file, guards against sending one twice, and matches what the bank sends back to the payment it is about. Direct Deposit (`orchardcore-banking`) and Bank Debits (`orchardcore-bank-debits`) build on it.

### Guidelines

- Install `CrestApps.OrchardCore.Banking` in the web/startup project. Reference `CrestApps.OrchardCore.Banking.Abstractions` from your module, plus `CrestApps.OrchardCore.Ach.Core` for a transport. Namespaces: `CrestApps.OrchardCore.Banking.AchOrigination`, `.Models` and `.Services`.
- Make files only with `IAchFileService.CreateAsync`. Never call `IAchFileWriter` or take trace numbers yourself: every file of one originating bank shares one number series, or a return matches two payments.
- To pay people or businesses, record disbursements (`IDisbursementService`); to collect from customers, use Bank Debits. Make files yourself only for another kind of payment.
- Register an `IAchEntryHandler` for your `OwnerKind`. Without one the file is made but can't be sent.
- Record a payment as paid or settled only after its file was sent, and never while a return names it.
- Don't call `SaveChangesAsync` in a handler or an observer: the import saves everything together.
- Never log, show or return an account number or a file's content. Show `AchOriginatedEntry.AccountNumberLastFour`.
- All recipe JSON must be wrapped in `{ "steps": [...] }`. All C# classes must use the `sealed` modifier, except View Models.

### Features

| Feature (category Finance) | ID | Depends on |
|---|---|---|
| ACH Origination | `CrestApps.OrchardCore.Banking.AchOrigination` | Bank Accounts |
| Direct Deposit | `CrestApps.OrchardCore.Banking.DirectDeposit` | Disbursements, ACH Origination |
| Bank Debits | `CrestApps.OrchardCore.Banking.BankDebits` | Direct Deposit, Payment Authorizations |

The ACH library (`CrestApps.OrchardCore.Ach.Abstractions` and `CrestApps.OrchardCore.Ach.Core`) is not a feature: call `services.AddAchCore()`. See [references/ach-library.md](references/ach-library.md).

## Pages and Permissions

| Page | Permission |
|---|---|
| **Banking > ACH files** (**Download**, **Send to the bank**, **Mark sent**, **Not uploaded, let it be sent**, **Let it be sent again**, **Mark accepted**, **Mark rejected or not sent**) | `ViewAchFiles`; `DownloadAchFiles` to download, `TransmitAchFiles` for the rest |
| **Banking > ACH returns** (**Import the bank's file**, **Apply the change**, **Try again**, **Apply to this payment**, **Settle the return**) | `ViewAchFiles`; `ManageAchReturns` for the actions |
| **Banking > ACH originators** | `ManageAchOriginators` |
| **Settings > Banking** (`AchOriginationSettings`: `SameDayEntryLimit` 1,000,000, `NoticeWindowDays` 6) | `ManageAchOriginators` |

- `ViewAchFiles` is implied by the other four. `DownloadAchFiles` is security critical: a file holds every full account number.
- Applying a notice of change also needs `ManageBankAccounts`.
- Publishing a data pipeline with **Read a disbursement batch file** needs `ManageDisbursements`, `TransmitAchFiles` and `DownloadAchFiles`.
- **Import a return file** on **Banking > Disbursement batches** needs `ManageAchReturns` too.
- Files and returns of a source the person may not see (`ISourceAccess`) are hidden.

## Originators

An `AchOriginatorProfile` belongs to one of the business's own checking or savings accounts, and one per account can be on. The `AchOriginatorProfiles` step (deployment step **ACH originators**) matches by id, then by name. Import `BankAccounts` first. `AchOriginationSettings` travels in the `Settings` step (deployment step **ACH origination settings**).

```json
{
  "steps": [
    { "name": "Feature", "enable": [ "CrestApps.OrchardCore.Banking.AchOrigination" ], "disable": [] },
    {
      "name": "AchOriginatorProfiles",
      "Originators": [
        {
          "Name": "Contoso payroll",
          "IsEnabled": true,
          "BankAccountId": "4hs2m8q1c7v3x9b5n0k6j4w2tr",
          "ImmediateOrigin": "1123456789",
          "ImmediateOriginName": "CONTOSO LTD",
          "CompanyName": "CONTOSO LTD",
          "CompanyIdentification": "1123456789",
          "CompanyEntryDescription": "PAYROLL",
          "AllowSameDay": false,
          "IncludeOffset": false,
          "MaxFileCredits": 50000,
          "MaxDayDebits": 25000
        }
      ]
    }
  ]
}
```

Also `ImmediateDestination`, `ImmediateDestinationName` and `OriginatingRoutingNumber` (empty for the account's own bank), `CompanyDiscretionaryData`, `TransportName` (empty sends by hand), `MaxDayCredits`, `MaxFileDebits`, and the alert rates in percent `UnauthorizedReturnRateLimit` (0.5), `AdministrativeReturnRateLimit` (3) and `OverallReturnRateLimit` (15). Files and returns are never exported.

`NachaOriginSettings` on a bank account is the earlier shape. Its values move to an originator by themselves, also when a recipe still imports it; write `AchOriginatorProfiles` in new recipes.

## Make a File

```csharp
var profile = await achOriginatorProfileService.FindForAccountAsync(businessAccount, cancellationToken);

if (profile is null || await achFileService.CheckArrivalDateAsync(profile, collectOn, cancellationToken) is not null)
{
    return;
}

var result = await achFileService.CreateAsync(new AchFileCreateRequest
{
    Profile = profile,
    OwnerKind = "InvoiceCollection",
    GroupId = run.ItemId,
    Batches =
    {
        new AchFileCreateBatch
        {
            SecCode = AchSecCodes.Ccd,
            EffectiveDate = collectOn,
            Entries =
            [
                new AchFileCreateEntry
                {
                    OwnerId = collection.ItemId,
                    BankAccountId = collection.BankAccountId,
                    Name = "Fabrikam Inc",
                    Amount = 1250.50m,
                    IsDebit = true,
                },
            ],
        },
    },
}, cancellationToken);
```

- `result.Succeeded` is `false` with `Errors` when refused, and nothing is recorded. Keep each `result.TraceNumbers[ownerId]` on your record. The file, its entries and your changes are saved in one unit of work.
- Asking again for the same `OwnerKind` and `GroupId` returns the same file (`AlreadyExisted`), and is refused when the entries differ. A payment in another file that wasn't rejected is refused, so a new attempt needs a new `OwnerId`.
- `CheckArrivalDateAsync` returns why a day can't be used, or `null`: it must be a banking day of the Federal Reserve that is not past, and today only when the originator allows same-day entries. `CreateAsync` also checks the originator's limits for a file and a day, and that each other side is a verified checking or savings account with numbers.

## Send It Once

`AchFileStatus` moves only as `AchFileStatuses.Transitions` allows:

| Status | Shown as | Moves to |
|---|---|---|
| `Created` | **Not sent**, or **Downloaded, not marked sent** | `Transmitting`, `Transmitted`, `Rejected` |
| `Transmitting` | **Being sent** | `Created`, `Transmitted`, `Rejected` |
| `Transmitted` | **Sent** | `Acknowledged`, `Rejected` |
| `Acknowledged` | **Accepted by the bank** | `Rejected` |
| `Rejected` | **Rejected or not sent** | none |

| `IAchFileService` member | Does |
|---|---|
| `TransmitAsync` | Hands the file to the originator's transport. The manual one leaves it `Created`: it was not sent. |
| `DownloadAsync` | Gives the content once the download is recorded. After that the site doesn't send the file until a person calls it sent or not uploaded. |
| `ClaimAsync`, `CompleteClaimAsync` | For something other than the transport that delivers the file. Keep `File.ClaimToken`; when completing fails, tell a person, because the bank may have the file twice. |
| `MarkTransmittedAsync`, `AcknowledgeAsync`, `ConfirmNotUploadedAsync`, `ReopenAsync`, `RejectAsync` | Record what a person says. `ReopenAsync` and `RejectAsync` are refused for 30 minutes while the file may be on its way, and once the bank answered about it. |
| `CheckSendAsync`, `MayBeAtBankAsync` | Why the site can't send it now; whether the bank may have it, so ask before giving it out. |
| `FindByIdAsync`, `FindByGroupAsync`, `ListWaitingAsync` | Find files. `ListWaitingAsync(ownerKind)` lists every file that waits, however old. |

- Once a file may have left the site, only the bank's answer or a person moves it. A file left `Transmitting` waits for someone to ask the bank.
- A disbursement batch paid by bank file settles only after its file is recorded as sent.
- `RejectAsync` closes the payments through their handler. Any file but a waiting one that nobody downloaded needs `notProcessed: true`.

## Returns and Notices of Change

`IAchReturnService` is the only way to apply what the bank sends back:

```csharp
var result = await achReturnService.ImportAsync(new AchReturnImportRequest
{
    Content = fileText,
    FileName = "returns-2026-12-22.txt",
    ApplyNotices = false,
    Access = access,
}, cancellationToken);
```

Set `Access` to the `SourceAccessFilter` of the person; it is unrestricted by default. The result has `Completed`, `Returned`, `Corrected`, `AccountsToCheck`, `Pending`, `NeedsReview`, `Unmatched`, `AlreadyImported`, `Items`, `Problems` (the first 100) and `MoreProblems`.

| Line | What happens |
|---|---|
| Return (R01 to R53, R80 to R85) that fits one payment | The handler closes the payment once (`Applied`), however often the file is imported |
| Dishonored (R61 to R70) or contested (R71 to R79) return | Waits for a person (`NeedsReview`); it never closes a payment |
| Notice of change (C01, C02, C03, C05, C06, C07) | `Pending` until applied by its `DueDate`, or applied at once with `ApplyNotices` |
| Names another bank, amount or account, or its file isn't recorded as sent, or its feature is off | `NeedsReview` with the reason in `Note`; `CanRetry` when **Try again** helps |
| No payment has the trace number | `Unmatched` |

| Member | Does |
|---|---|
| `ReceiveAsync(applyNotices)` | Imports the files waiting at the transports |
| `ApplyNoticeAsync`, `ApplyPendingNoticesAsync` | Correct the bank account, only while it still has the numbers the entry was sent with |
| `RetryAsync` | Tries a line with `CanRetry` again |
| `ListPaymentsAsync`, `ApplyToPaymentAsync` | Apply a return to the payment a person says it is about |
| `ListHeldPaymentsAsync`, `ConfirmNotReturnedAsync` | A payment a return names isn't recorded as paid until a person says it was not returned |
| `ReviewAsync` | Records that someone looked. It changes no payment and ends no hold |

An applied notice makes a payee's account `Unverified`; one that is debited or checked by small deposits keeps its status. When a notice someone imported by hand corrected a number, `NeedsCheckBeforePayout` stops payouts to the account until it is verified again.

## Extension Points

| Contract | Register with | Use it to |
|---|---|---|
| `IAchEntryHandler` (`OwnerKind`, `ReturnAsync`, `RejectAsync`; optional `CheckSendAsync`, `FindUnregisteredAsync`, `ImportedAsync`) | `AddAchEntryHandler<T>()` | Close your payments when they are returned or their file is rejected. Required for each kind of payment |
| `IAchOriginationObserver` (`OnFileChangedAsync`, `OnReturnItemChangedAsync`) | `AddAchOriginationObserver<T>()` | Follow files and returns; start outside work after the commit |
| `IAchFileTransport` | `AddAchFileTransport<T>()` (`CrestApps.OrchardCore.Ach.Core`) | Deliver files and fetch returns another way; choose it in the originator's **Files are sent** |

```csharp
public sealed class InvoiceCollectionAchEntryHandler : IAchEntryHandler
{
    private readonly IInvoiceCollectionService _collections;

    internal readonly IStringLocalizer S;

    public InvoiceCollectionAchEntryHandler(
        IInvoiceCollectionService collections,
        IStringLocalizer<InvoiceCollectionAchEntryHandler> stringLocalizer)
    {
        _collections = collections;
        S = stringLocalizer;
    }

    public string OwnerKind => "InvoiceCollection";

    // Return why the record can't be returned, or null when it was. The import saves the change.
    public async Task<string> ReturnAsync(AchOriginatedEntry entry, AchReturnItem item, CancellationToken cancellationToken = default)
        => await _collections.MarkReturnedAsync(entry.OwnerId, item.Code, cancellationToken)
            ? null
            : S["The collection no longer exists."];

    public async Task RejectAsync(AchOriginatedFile file, IReadOnlyList<AchOriginatedEntry> entries, CancellationToken cancellationToken = default)
    {
        foreach (var entry in entries)
        {
            await _collections.MarkNotSentAsync(entry.OwnerId, cancellationToken);
        }
    }
}
```

`IInvoiceCollectionService` stands for your own service. Register the handler in `Startup` with `services.AddAchEntryHandler<InvoiceCollectionAchEntryHandler>()`. A transport sample is in [references/ach-library.md](references/ach-library.md).

## Workflows, Report and Audit

| Activity (category Banking) | Notes |
|---|---|
| **ACH File Transmitted** (`AchFileTransmittedEvent`) | Once per file sent: `FileId`, `FileName`, `OriginatorId`, `OriginatorName`, `OwnerKind`, `GroupId`, `EntryCount`, `TotalCredits`, `TotalDebits`, `Reference`, `Actor` |
| **ACH Return Received** (`AchReturnReceivedEvent`) | Once per return: `ReturnId`, `Kind`, `Status`, `Code`, `Action`, `TraceNumber`, `Name`, `Amount`, `IsDebit`, `OwnerKind`, `OwnerId`, `FileId`, `Note`, `Actor` |
| **ACH Notice of Change Received** (`AchNocReceivedEvent`) | Once per notice, with `DueDate` |
| **Apply ACH Returns** (`ApplyAchReturnsTask`) | Imports the text of its Liquid template, or the files waiting at the transports when it is empty; `ApplyNotices`; outcomes `Done`, `NeedsReview`, `Failed`; output `AchReturns` |

The report **ACH return rates** (`ach-return-rates`) needs Reports and `ViewAchFiles`. It counts the entries sent and returned in the period per originator, credits and debits apart, with an alert when debits pass one of the originator's limits. Audit Trail has the category **ACH origination**.

## Confirm With the Bank

The defaults aren't verified against the Nacha Operating Rules. Confirm same-day limits and cut-off times, the days to apply a notice, return rate limits, the offset entry and a test file with the originating bank.

## Troubleshooting

| Symptom | Check |
|---|---|
| File refused | No originator that is on for the account, an arrival day that isn't a banking day, a limit, a routing number with a wrong check digit, an account that isn't verified, or a payment already in another file. |
| File can't be sent | No handler for its `OwnerKind` (its feature is off), someone downloaded it, its arrival day passed, or a line of the bank can be about one of its payments. |
| File stays **Being sent** | The send stopped half way. Ask the bank, then **Mark sent**, **Let it be sent again** or **Mark rejected or not sent**. |
| Payment never settles | Its file isn't marked sent, or a return names it: apply the return or settle it as not returned. |
| **Mark rejected or not sent** is refused | The bank sent something back about the file, so it processed it. |
