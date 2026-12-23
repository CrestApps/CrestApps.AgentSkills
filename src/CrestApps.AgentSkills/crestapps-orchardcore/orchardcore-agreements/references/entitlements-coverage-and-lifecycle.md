# Entitlements, Coverage and Life Cycle

Supporting material for [SKILL.md](../SKILL.md).

## Agreement Types

An `AgreementType` (`IAgreementTypeManager`) is a template: kind, term, rounding, currency, entitlements, coverage rules, recurring lines and renewal policy. `IAgreementTypeService.NewFromTypeAsync(typeId)` copies it onto a new agreement with entitlement ids of its own. Later changes to the type don't reach it.

## Entitlements

| `AgreementEntitlement` | Meaning |
|---|---|
| `Kind`, `Amount` | `Hours` (minutes), `Money` (the agreement's currency), `Incidents` (a count) or `Unlimited` |
| `Period` | `Term` (one block), `Month`, `Quarter` or `Year`, by the calendar in the agreement's time zone |
| `From` | First day it counts, for one added while in force |
| `Rollover` | `Mode` `None`, `Carry` or `CarryCapped` (`CapPercent`), and `ExpiresAfterPeriods` |
| `Purchases` | Top-ups, each valid `From` to `To`; they never roll over |
| `TopUp` | The automatic one: `ThresholdPercent`, `Amount`, `ValidMonths`, `Price` |
| `OverageRate` | The price of an hour past the allowance; `0` is free, `null` is not agreed |

Usage draws from carried amounts first (oldest first), then the allowance, then purchases (earliest end first); the rest is overage. Money entitlements, priced top-ups and milestones are offered only once a billing feature says it bills them (`AddAgreementBilling`): Agreement Billing bills top-ups and milestones.

**Closed periods.** Three days after a period ends the task writes an `AgreementClosedPeriod` with the id `{agreement}:{entitlement}:{first day}`, which never changes. Work logged later counts in the next open period, or, when the agreement ended without a renewal, in an `AgreementLateAdjustment` for up to 90 days. Deleted work gives nothing back. A new overage rate goes for the periods that start on the day its amendment takes effect, or later.

## Coverage

A `CoverageRule` has `Include` (covers or leaves out) and lists that must all match: `SubjectFilters` (`RecordKind`; with Tickets `Desk`, `TicketType`, `Category`), `TimeStageIds`, `SiteIds`, `TimeWindow` (`HoursScheduleId`, `Inside`). `WorkRoleIds` and `RateCardId` are kept as data. A rule with no lists covers all work.

`IAgreementCoverageService.ResolveAsync(CoverageRequest)` returns a `CoverageDecision` (`AgreementId`, `EntitlementId`, `Reason`). Among the account's agreements in force with a matching include rule it takes non-umbrella first, then the rule that names the most criteria, the earliest start, the account's default (`IsAccountDefault`) and the lowest number; one with a matching exclude rule is passed over.

## Recurring Lines

`AgreementAddition`: `Description`, `ProductId`, `Quantity` or `QuantitySource`, `UnitPrice`, `UnitCost`, `Frequency` (`Month`, `Quarter`, `Year`), `Timing` (`Advance`, `Arrears`), `ProRata` (`None`, `Daily`), `Start`, `End`, `TaxCategoryCode`, `TaxTreatment`.

```csharp
public sealed class ManagedDeviceQuantitySource : IAdditionQuantitySource
{
    private static readonly LocalizationSource _displayName = LocalizationSource.Create<ManagedDeviceQuantitySource>("Managed devices");

    private readonly IDeviceStore _devices;

    public ManagedDeviceQuantitySource(IDeviceStore devices)
    {
        _devices = devices;
    }

    public string Kind => "ManagedDevices";

    [JsonIgnore]
    public LocalizationSource DisplayName => _displayName;

    // null when it can't be read now: the line waits.
    public async Task<decimal?> GetQuantityAsync(Agreement agreement, DateOnly date, CancellationToken cancellationToken = default)
        => await _devices.CountAsync(agreement.AccountId, date, cancellationToken);
}

// Startup: services.AddAdditionQuantitySource<ManagedDeviceQuantitySource>();
```

`IDeviceStore` stands for your own store.

## Commands

| Service | Use |
|---|---|
| `IAgreementLifecycleService.ApplyAsync(id, AgreementAction)` | `Activate`, `SendForSignature`, `Sign`, `Suspend`, `Resume`, `Cancel`. Canceling also cancels a renewal that hasn't started |
| `IAgreementRenewalService` | `RenewAsync(id, upliftPercent)` makes the next version from the day after the end; `PrepareRenewalAsync` works it out without saving; `RenewWithAsync(id, renewal)` saves an agreed one, once |
| `IAgreementAmendmentService.AmendAsync(id, change, reason, effectiveDate)` | Changes an agreement in force, today or from an earlier day, never a later one, and keeps an `AgreementAmendment` |
| `IAgreementTopUpService.TopUpAsync(id, entitlementId, requestId, amount, validMonths)` | The same request id buys once |
| `IAgreementMilestoneService.MarkAsync` | Marks a milestone billable or billed |

```csharp
var result = await agreementAmendmentService.AmendAsync(
    agreementId,
    agreement => agreement.Entitlements[0].Amount = 900m,
    reason: "Added five hours a month.",
    cancellationToken: cancellationToken);

if (!result.Succeeded)
{
    // result.Errors says why; result.CanRetry when someone changed the agreement at that moment.
}
```

These return an `AgreementCommandResult`. Authorize the user first.

## Renewals

- `RenewalPolicy.AutoRenew` renews by itself at the end, with `UpliftPercent` on the recurring lines and a term of `TermMonths` (1 to 120; empty repeats the agreement's own length). A renewal that fails expires the agreement and tells the account manager.
- `RenewalPolicy.ByProposal` never renews by itself: the client signs a renewal proposal. It needs a feature that calls `AddAgreementRenewalByProposal()`, such as Proposals, and never goes with `AutoRenew`.
- An agreement renewed before its end stays `Active` until then, and becomes `Renewed` the day after.
- List usage for `IAgreementVersionService.ListIdsAsync(agreement)` (it and the versions before it) when your records keep the agreement they were made under.

## Account Scope

A user with only `ViewAccountAgreements` sees the agreements of the accounts every registered `IAccountScopeService` (`CrestApps.OrchardCore.Accounts.Services`, Accounts.Abstractions) lists for them. No module registers one, so until yours does the permission shows no agreement.

```csharp
public sealed class PortfolioAccountScopeService : IAccountScopeService
{
    private readonly IPortfolioStore _portfolios;

    public PortfolioAccountScopeService(IPortfolioStore portfolios)
    {
        _portfolios = portfolios;
    }

    // The content item ids of the accounts the user looks after, or none.
    public Task<IReadOnlyCollection<string>> GetAccountIdsAsync(string userId, CancellationToken cancellationToken = default)
        => _portfolios.ListAccountIdsAsync(userId, cancellationToken);
}

// Startup: services.AddScoped<IAccountScopeService, PortfolioAccountScopeService>();
```

`IPortfolioStore` stands for your own store.

## Upgrading

An agreement stored with only `Hours` is read as one Hours entitlement; the resumable step `Agreements.EntitlementsFromHours` writes it, and Tickets' `Tickets.AgreementCoverageFromTerms` writes ticket terms as coverage rules. Until the second has verified, a ticket of an account whose agreements have ticket terms takes the earliest one in force whose terms cover it; every other ticket goes through the coverage service.
