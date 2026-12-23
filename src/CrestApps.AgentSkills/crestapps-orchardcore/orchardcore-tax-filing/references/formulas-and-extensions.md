# Formulas and extensions

## Formula functions

Every form sees the built-in Data Pipelines functions (`ROUND`, `GREATEST`, `LEAST`, `IF`, `COALESCE`, `IN`, `ABS`, `FLOOR`, `CEILING`, `MOD`...), the functions of every form, and its own source's (`TaxFormFunctionCatalog.For(source)`), never data pipelines or reports.

### Every form (`TaxFormFunctions`)

| Function | Gives |
| --- | --- |
| `VALUE(name, [fallback])` | The form's yearly value for the filing's year (the latest year at or before it), such as `VALUE('ReportingThreshold')` |
| `TOTAL(number)` | From a filing field, a recipient field's total over the recipients reported |
| `RECIPIENTS()` | How many recipients (statements) were reported |
| `ISACCOUNT(number, shape)` | `#` a digit, `@` a letter, anything else itself; spaces and dashes ignored: `ISACCOUNT(ACCOUNT('CA'), '#########RP####')` |
| `FILINGYEAR()`, `FILINGQUARTER()` | The filing's year; its quarter (0 for a yearly form, and for an annual return) |

### Sales tax returns (`SalesTaxFormFunctions`, source `SalesTax`)

| Function | Gives |
| --- | --- |
| `AMOUNT(kind, [jurisdiction], [taxType], [category])` | The amounts of the lines of a kind; an empty or `*` filter matches anything, a line without `JurisdictionId` is the return's own |
| `TAX(kind, [jurisdiction], [taxType], [category])` | The tax of those lines: `TAX('TaxableSales', 'us-mi')` |
| `HASLINES(kind, ...)` | True when there is such a line |
| `LINEAMOUNT(formLine)`, `LINETAX(formLine)` | Lines a provider gave a `FormLine`, such as `LINETAX('5g')` |
| `REGISTRATION(figure)` | `'Number'`, `'Jurisdiction'`, `'TaxType'` or `'Name'` of the registration |
| `DAYSLATE()`, `MONTHSLATE()`, `ONTIME()` | Days or months (a month begun counts) after the due date; on time. A draft past due counts as filed today |
| `PAID()`, `PAIDEARLIER()`, `AMENDMENT()` | Paid on the return with what the returns it corrects got; paid with the earlier returns; 0 for an original, 1 for the first amendment |
| `ISRECONCILIATION()`, `PERIODMONTHS()` | The yearly return filed besides the periodic ones; 1, 3 or 12 |

Penalty, interest and discount patterns:

| Line | Formula |
| --- | --- |
| Discount for filing on time, capped | `IF(ONTIME(), LEAST(ROUND([6] * VALUE('DiscountRate'), 2), VALUE('DiscountCap')), 0)` |
| Penalty, 5% a month up to 25% | `IF(ONTIME(), 0, ROUND(LEAST([6] * 0.05 * MONTHSLATE(), [6] * 0.25), 2))` |
| Interest by the day | `ROUND([6] * VALUE('InterestRate') / 365 * DAYSLATE(), 2)` |
| Monthly cap on a quarterly return | `LEAST(ROUND([6] * 0.005, 2), 15 * PERIODMONTHS())` |
| Amended return's credit for what was paid | `IF(AMENDMENT() > 0, PAIDEARLIER(), 0)` |

Payroll's functions (`WAGES`, `TAX`, `TAXABLE`, `HASTAX`, `PAYKIND`, `PAYCODEFIELD`, `GROSS`, `HEADCOUNT`, `DEPOSITS`, `RULE`, `ACCOUNT`, `REGIONWAGES`, `REGIONTAX`, `LOCALWAGES`, `LOCALTAX`, `DENTALCODE`) are in `orchardcore-payroll`.

## A function provider of your own source

```csharp
using CrestApps.OrchardCore.Taxation.Core.TaxForms;
using OrchardCore.DataSources;
using OrchardCore.DataSources.Expressions;

public sealed class GrantTaxFormFunctions : ITaxFormFunctionProvider
{
    // Only forms of the "Grants" source see these functions.
    public string Source => "Grants";

    public IEnumerable<ExpressionFunction> GetFunctions()
    {
        yield return new ExpressionFunction
        {
            Name = "AWARDED",
            Category = "Grants",
            Signature = "AWARDED()",
            Description = "The amount awarded to the recipient in the period.",
            MinArguments = 0,
            MaxArguments = 0,
            ReturnType = _ => DataFieldType.Decimal,
            Invoke = (_, expression) => TaxFormFormulaContext.DataOf<GrantRecipientData>(expression)?.Awarded,
        };
    }
}

// In the module's Startup:
// services.AddTaxFormSource("Grants", LocalizationSource.Create<Startup>("Grants"), LocalizationSource.Create<Startup>("The forms a foundation files for the grants it awarded."));
// services.AddTaxFormFunctions<GrantTaxFormFunctions>();
```

## A field of your own on the payment form

```csharp
using CrestApps.OrchardCore.Taxation.Models;
using Microsoft.Extensions.Localization;
using OrchardCore.DisplayManagement.Handlers;
using OrchardCore.DisplayManagement.Views;
using OrchardCore.Localization;

internal sealed class PaidFromDisplayDriver : DisplayDriver<TaxReturnPaymentEntry>
{
    // Joins the form's Payment card: a card is identified by the text of its source.
    private static readonly LocalizationSource _paymentSource = LocalizationSource.Create<PaidFromDisplayDriver>("Payment");

    internal readonly IStringLocalizer S;

    public PaidFromDisplayDriver(IStringLocalizer<PaidFromDisplayDriver> stringLocalizer)
    {
        S = stringLocalizer;
    }

    public override IDisplayResult Edit(TaxReturnPaymentEntry entry, BuildEditorContext context)
        => entry.Return?.JurisdictionId == "us-mi"
            ? Initialize<PaidFromViewModel>("TaxReturnPaymentEntryPaidFrom_Edit", model => model.AccountId = entry.Payment.Properties.GetValueOrDefault("PaidFrom") as string)
                .Location(l => l.Zone("Content", "5").Card(_paymentSource, "10"))
            : null;

    public override async Task<IDisplayResult> UpdateAsync(TaxReturnPaymentEntry entry, UpdateEditorContext context)
    {
        if (entry.Return?.JurisdictionId != "us-mi")
        {
            return null;
        }

        var model = new PaidFromViewModel();

        await context.Updater.TryUpdateModelAsync(model, Prefix);

        if (string.IsNullOrEmpty(model.AccountId))
        {
            context.Updater.ModelState.AddModelError(Prefix + "." + nameof(model.AccountId), S["Choose the account the payment came from."]);
        }

        entry.Payment.Properties["PaidFrom"] = model.AccountId;

        return Edit(entry, context);
    }
}

// services.AddDisplayDriver<TaxReturnPaymentEntry, PaidFromDisplayDriver>();
```

The same pattern adds submit options to the **Electronic filing** card: a `DisplayDriver<EFileSubmissionRequest>` that checks `request.Target` and writes into `request.Options`.

## A filing channel

```csharp
using System.Text.Json.Serialization;
using CrestApps.OrchardCore.Taxation.Models;
using CrestApps.OrchardCore.Taxation.Services;
using OrchardCore.Localization;

public sealed class StateGatewayEFileTransport : IEFileTransport
{
    private static readonly LocalizationSource _displayName = LocalizationSource.Create<StateGatewayEFileTransport>("State gateway");

    private readonly IStateGatewayClient _client;

    public StateGatewayEFileTransport(IStateGatewayClient client)
    {
        _client = client;
    }

    public string Name => "StateGateway";

    [JsonIgnore]
    public LocalizationSource DisplayName => _displayName;

    public bool IsManual => false;

    public bool SupportsTestSubmissions => true;

    public bool CanSend(EFileTarget target, string format)
        => target.JurisdictionId == "us-mi" && format == "MichiganXml";

    public async Task<EFileTransportResult> SendAsync(EFileSubmission submission, EFilePayload payload, CancellationToken cancellationToken = default)
    {
        // A test goes to the agency's acceptance testing system and never files the return.
        var receipt = await _client.SubmitAsync(payload.Content, submission.IsTest, cancellationToken);

        return new EFileTransportResult
        {
            Status = EFileSubmissionStatus.Submitted,
            ExternalId = receipt.SubmissionId,
            IsTest = submission.IsTest,
        };
    }

    public async Task<EFileTransportResult> CheckAsync(EFileSubmission submission, CancellationToken cancellationToken = default)
    {
        var answer = await _client.GetAcknowledgementAsync(submission.ExternalId, cancellationToken);

        var result = new EFileTransportResult
        {
            Status = answer.Accepted ? EFileSubmissionStatus.Accepted : EFileSubmissionStatus.Rejected,
            ConfirmationNumber = answer.ConfirmationNumber,
            FiledOn = answer.FiledOn,
            IsTest = submission.IsTest,
        };

        foreach (var error in answer.Errors)
        {
            result.Messages.Add(error);
        }

        return result;
    }
}

// services.AddEFileTransport<StateGatewayEFileTransport>();
```

The **Tax e-filing acknowledgements** background task calls `CheckAsync` every 15 minutes for up to 50 pending submissions; return `Submitted` while the agency hasn't answered.
