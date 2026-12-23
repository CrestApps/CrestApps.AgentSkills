# The ACH Library

`CrestApps.OrchardCore.Ach.Abstractions` and `CrestApps.OrchardCore.Ach.Core` write and read Nacha files. They are libraries, not a feature. Contracts are in `CrestApps.OrchardCore.Ach.Services`, models in `CrestApps.OrchardCore.Ach.Models`, and the code tables and registration in `CrestApps.OrchardCore.Ach`.

```csharp
services.AddAchCore();
```

It registers everything below once, however many modules call it. Register your own implementation of a contract before the call to replace it. Never write or parse a Nacha record yourself.

| Contract | Does |
|---|---|
| `IAchFileWriter` | `Write(AchFileRequest)`: PPD, CCD and WEB (`AchSecCodes`), credits and debits, prenotes, offset entries, one payment addenda per entry, controls. Throws `ArgumentException` for values that don't fit |
| `IAchFileReader` | `Read(text)` a whole file, `ReadReturns(text)` a return file, `ReadCorrection(code, correctedData)` a notice of change. Problems are listed in `Problems`, not thrown |
| `IAchReturnClassifier` | `Classify(code)`: `Action`, `RequiresReview`, `MaxRepresentments`, `IsUnauthorized`, `IsAdministrative`, `IsKnown`, `Kind` |
| `IBankingCalendar` | Federal Reserve holidays: `GetHolidays`, `IsHoliday`, `IsBusinessDay`, `NextBusinessDay`, `AddBusinessDays`, `GetSettlementDate` |
| `IAchFileTransport` | `SendAsync`, `ReceiveAsync`, `AcknowledgeAsync`. Only `ManualAchFileTransport` ships |

A module that sends money uses ACH Origination, not the writer: it keeps trace numbers unique per bank. The writer doesn't check a routing number's check digit, a zero amount or a banking day; `IAchFileService.CreateAsync` does.

## Return and Change Codes

| Codes | `AchReturnAction` |
|---|---|
| R01, R09 | `Retry` (at most twice) |
| R02, R03, R04 | `AccountUnusable` |
| R05, R07, R10, R11, R29 | `AuthorizationRevoked` |
| Any other | `Other` |

- Unauthorized rate: R05, R07, R10, R11, R29, R51. Administrative rate: R02, R03, R04.
- `AchReturnCodes.KindOf(code)` gives `Return`, `Dishonored` (R61 to R70) or `Contested` (R71 to R79). Only `Return` says that a payment came back.
- `AchReturnCodes.Describe(code, S)` and `AchChangeCodes.Describe(code, S)` give localized texts. Store the code and describe it where it is shown.

## A Transport

```csharp
public sealed class SftpAchFileTransport : IAchFileTransport
{
    private readonly IBankSftpClient _client;

    internal readonly IStringLocalizer S;

    public SftpAchFileTransport(
        IBankSftpClient client,
        IStringLocalizer<SftpAchFileTransport> stringLocalizer)
    {
        _client = client;
        S = stringLocalizer;
    }

    public string Name => "BankSftp";

    public LocalizedString DisplayName => S["Bank SFTP"];

    public async Task<AchTransmissionResult> SendAsync(AchTransportOriginator originator, AchOutgoingFile file, CancellationToken cancellationToken = default)
    {
        await _client.UploadAsync(originator.ImmediateDestination, file.FileName, file.Content, cancellationToken);

        return new AchTransmissionResult
        {
            Status = AchTransmissionStatus.Transmitted,
            Reference = file.FileName,
        };
    }

    // Give a file on every call until it is acknowledged.
    public async Task<IReadOnlyList<AchIncomingFile>> ReceiveAsync(AchTransportOriginator originator, CancellationToken cancellationToken = default)
        => await _client.ListReturnFilesAsync(originator.ImmediateDestination, cancellationToken);

    // Called only after what the file changed is saved.
    public Task AcknowledgeAsync(AchTransportOriginator originator, AchIncomingFile file, CancellationToken cancellationToken = default)
        => _client.ArchiveAsync(originator.ImmediateDestination, file.Key, cancellationToken);
}
```

- `IBankSftpClient` stands for your own client. Register the transport with `services.AddAchFileTransport<SftpAchFileTransport>()`; originators store its `Name` in `TransportName`.
- Return `Failed` with `Errors` only when the bank surely doesn't have the file. Throw when you can't tell: the file stays `Transmitting` until a person asks the bank.
- `AchTransmissionResult.Succeeded` is also `true` for `AwaitingManualUpload`, so it doesn't mean sent.
- `AchTransportOriginator` (`Id`, `Name`, `ImmediateDestination`, `ImmediateOrigin`) tells one transport which bank to use.
