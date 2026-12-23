# ACH Origination and the ACH Library

**ACH Origination** (`CrestApps.OrchardCore.Banking.AchOrigination`) is what every module goes through to send or collect US dollars by ACH bank file. It keeps the originator values the bank gave the business, records each file, and matches returns to payments. Direct Deposit and Bank Debits (`orchardcore-bank-debits`) build on it. Namespaces: `CrestApps.OrchardCore.Banking.AchOrigination`, `.Models` and `.Services`.

## Pages and Permissions

| Page | Permission |
|---|---|
| **Banking > ACH files** (download, **Mark sent**, **Let it be sent again**, **Mark rejected or not sent**) | `ViewAchFiles`; `TransmitAchFiles` and `DownloadAchFiles` for the actions |
| **Banking > ACH returns** (import, apply, **Try again**, **Apply to this payment**, review) | `ViewAchFiles`; `ManageAchReturns` for the actions |
| **Banking > ACH originators** | `ManageAchOriginators` |
| **Settings > Banking** (`AchOriginationSettings`: `SameDayEntryLimit` 1,000,000, `NoticeWindowDays` 6) | `ManageAchOriginators` |

`DownloadAchFiles` is security critical: a file holds every full account number. `ViewAchFiles` is implied by the other four. Applying a notice of change also needs `ManageBankAccounts`.

## Originators in Recipes

The `AchOriginatorProfiles` step (deployment step **ACH originators**) matches by id, then by name. Import `BankAccounts` first. One profile per bank account can be on.

```json
{
  "steps": [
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

Also `ImmediateDestination`, `ImmediateDestinationName` (empty for the account's own bank), `OriginatingRoutingNumber`, `CompanyDiscretionaryData`, `TransportName` (empty sends by hand), `MaxDayCredits`, `MaxFileDebits`, and the alert rates `UnauthorizedReturnRateLimit`, `AdministrativeReturnRateLimit` and `OverallReturnRateLimit`. Files and returns are never exported.

`NachaOriginSettings` on a bank account is the earlier shape. A recipe that still has it is accepted and the values move to an originator when the account is saved; write `AchOriginatorProfiles` in new recipes.

## Make a File

```csharp
var profile = await achOriginatorProfileService.FindForAccountAsync(businessAccount, cancellationToken);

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

- Asking again for the same `OwnerKind` and `GroupId` returns the same file. A payment in another file that wasn't rejected is refused, so a new attempt needs a new `OwnerId`.
- The arrival day must be a banking day of the Federal Reserve; today only when the originator allows same-day entries. Limits of a file and a day are checked.
- Register an `IAchEntryHandler` for your `OwnerKind` (`AddAchEntryHandler<T>()`). Without one the file can't be sent.

| Seam | Register with | Use it to |
|---|---|---|
| `IAchEntryHandler` (`OwnerKind`, `CheckSendAsync`, `ReturnAsync`, `RejectAsync`, `ImportedAsync`) | `AddAchEntryHandler<T>()` | Close your payments when they are returned or their file is rejected |
| `IAchOriginationObserver` | `AddAchOriginationObserver<T>()` | Follow files and returns; start outside work after the commit |
| `IAchFileTransport` | `AddAchFileTransport<T>()` | Deliver files and fetch returns another way; choose it in the originator's **Files are sent** |

## Send It, and Read the Returns

- Statuses: `Created`, `Transmitting`, `Transmitted`, `Acknowledged`, `Rejected`. A file is never sent twice by itself: once it was downloaded, only a person or the bank's answer moves it.
- `TransmitAsync` uses the originator's transport; `ClaimAsync` and `CompleteClaimAsync` are for something else that delivers it; `MarkTransmittedAsync`, `ReopenAsync`, `ConfirmNotUploadedAsync` and `RejectAsync` record what a person says.
- Each returned line is matched by trace number and applied once. Dishonored (R61 to R70) and contested (R71 to R79) returns, and lines that don't fit their payment, wait for a person.
- A notice of change (C01, C02, C03, C05, C06, C07) corrects the account. A payee's account becomes `Unverified`; one that is debited or checked by small deposits keeps its status. When someone imported the notice by hand, `NeedsCheckBeforePayout` stops payouts to it until it is verified again.

## Workflows, Report and Audit

| Activity (category Banking) | Notes |
|---|---|
| **ACH File Transmitted**, **ACH Return Received** (`Kind`, `Action`), **ACH Notice of Change Received** (`DueDate`) | Once per file or line |
| **Apply ACH Returns** (`ApplyAchReturnsTask`) | Imports the text of its Liquid template, or the files waiting at the transports; `ApplyNotices`; outcomes `Done`, `NeedsReview`, `Failed` |

The report **ACH return rates** (`ach-return-rates`) needs Reports and `ViewAchFiles`. Audit Trail has the category **ACH origination**.

## The ACH Library

`CrestApps.OrchardCore.Ach.Abstractions` and `CrestApps.OrchardCore.Ach.Core` are libraries, not a feature. Call `services.AddAchCore()`. Never write or parse a Nacha record yourself.

| Contract | Does |
|---|---|
| `IAchFileWriter` | `Write(AchFileRequest)`: PPD, CCD and WEB, credits and debits, prenotes, offset entries, addenda and controls. Throws `ArgumentException` for values that don't fit |
| `IAchFileReader` | `Read`, `ReadReturns`, `ReadCorrection`; problems are listed, not thrown |
| `IAchReturnClassifier` | `Classify(code)`: `Retry` (R01, R09), `AccountUnusable` (R02, R03, R04), `AuthorizationRevoked` (R05, R07, R10, R11, R29) or `Other` |
| `IBankingCalendar` | Federal Reserve holidays, `IsBusinessDay`, `NextBusinessDay`, `AddBusinessDays`, `GetSettlementDate` |
| `IAchFileTransport` | Only the manual one ships |

`AchReturnCodes.Describe(code, S)` and `AchChangeCodes.Describe(code, S)` give localized texts. Modules that send money should use ACH Origination, which keeps trace numbers unique per bank, not the writer directly.

## Confirm With the Bank

The defaults aren't verified against the Nacha Operating Rules. Confirm same-day limits, the days to apply a notice, return rate limits, the offset entry and a test file with the originating bank.
