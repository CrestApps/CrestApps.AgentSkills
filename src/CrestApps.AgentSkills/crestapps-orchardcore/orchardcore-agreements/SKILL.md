---
name: orchardcore-agreements
description: Skill for the CrestApps Orchard Core Agreements module (CrestApps.OrchardCore.Agreements), contracts with accounts. Covers the Agreement record with its SA- number, status and period, agreement types and kinds, entitlements (hours, money, incidents, unlimited) with rollover, purchases and top-ups, closed periods, coverage rules and IAgreementCoverageService, recurring lines with quantity sources, milestones, IAgreementLifecycleService, renewals and versions, amendments, IAgreementUsageProvider and IAgreementBalanceService, the customer portal, permissions, the Agreements, AgreementTypes and AgreementAmendments steps, workflows, reports and data sets. Use this skill when requests mention service agreements, support or retainer contracts, prepaid hours, entitlements, contract renewal or agreement expiry. Strong matches include Agreement, AgreementEntitlement, CoverageRule, AgreementAddition, RenewalPolicy, IAgreementManager, IAgreementObserver and TicketAgreementTerms.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Agreements

## Contracts With Accounts, Shared by Every Module

You are an Orchard Core expert. Generate accurate setup, recipes and extension code for the CrestApps Agreements module. An agreement is a contract with an account: its period and status, what it gives (entitlements), what it covers, and the recurring lines and prices agreed. One agreement carries the terms of several modules at once: Tickets keeps the desks and ticket types it covers and their service-level policy, Work Orders keeps visit schedules, and both count the time they spend against its hours.

### Guidelines

- Install `CrestApps.OrchardCore.Agreements` in the web/startup project. It depends on Accounts (`orchardcore-accounts`).
- Reference `CrestApps.OrchardCore.Agreements.Abstractions` (models, `IAgreementManager`, `IAgreementBalanceService`, `IAgreementUsageProvider`, `IAgreementObserver`, `IAgreementTermsValidator`, `AgreementsConstants`, `AgreementsPermissions`) or `CrestApps.OrchardCore.Agreements.Core` (`AddAgreementsCore()`, store, `AgreementHandler`, `AgreementBalanceService`, `AgreementLifecycle`, `AgreementPeriods`, `AgreementBurnDown`) from your module.
- Move an agreement's status only through `IAgreementLifecycleService`, renew it with `IAgreementRenewalService`, change its terms in force with `IAgreementAmendmentService` and buy extra with `IAgreementTopUpService`. Each takes the agreement's lock.
- Agreements bills nothing. Enable Agreement Billing (`orchardcore-agreement-billing`) to invoice its lines, overage, milestones and top-ups, and Proposals (`orchardcore-proposals`) to have clients sign them online.
- An agreement covers only the work its coverage rules cover. Without a rule its hours are never used.
- Write agreements through `IAgreementManager` (an `ICatalogManager<Agreement>`) so numbering, validation and every terms validator run.
- Keep your module's terms in `agreement.Properties` (`agreement.Put(new MyTerms { ... })`), not in a separate store.
- All recipe JSON must be wrapped in `{ "steps": [...] }`.
- All C# classes must use the `sealed` modifier, except View Models.

### Feature

| Feature | ID | Depends on |
|---|---|---|
| Agreements | `CrestApps.OrchardCore.Agreements` | `CrestApps.OrchardCore.Accounts`, `CrestApps.OrchardCore.Resources` |

Category **Organization**.

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.Agreements"
      ],
      "disable": []
    }
  ]
}
```

## The Agreement

`Agreement` is a `CatalogItem` in the `Agreements` collection (`AgreementIndex`).

| Member | Meaning |
|---|---|
| `Number` | `SA-00042`, from the locked `Agreements.Agreement` number sequence |
| `Name`, `Notes` | What people call it, notes for the people who work under it |
| `Status` | `Draft`, `PendingSignature`, `Active`, `Paused` (shown as Suspended), `Expired`, `Canceled`, `Renewed`; only an active agreement in its period is in force (`IsInForceOn(date)`). `SignedUtc`, `CanceledUtc` and `Suspensions` say when |
| `Kind`, `TypeId` | `RecurringService`, `BlockHours`, `Retainer`, `PerIncident`, `TimeAndMaterials`, `FixedPrice` or `Umbrella`; the agreement type it was made from |
| `AccountId` | The account content item it is with |
| `StartDate`, `EndDate` (`DateOnly`), `TimeZoneId` | The period in its time zone; no end runs until canceled |
| `Currency` | Three-letter code of all its amounts; required once it has a price |
| `Entitlements` | What it gives; see the [reference](references/entitlements-coverage-and-lifecycle.md) |
| `CoverageRules` | The work it covers or leaves out |
| `Additions`, `Milestones` | Recurring lines and the milestones of a fixed price |
| `RenewalPolicy` | `AutoRenew` or `ByProposal`, `UpliftPercent`, `TermMonths` |
| `VersionNumber`, `ParentAgreementId`, `RenewedById` | The renewal chain |
| `ClosedPeriods`, `LateAdjustments` | What periods that are over gave and used |
| `Hours` | The earlier shape of one Hours entitlement (`Kind` `None`, `Block` or `MonthlyAllowance`, `Hours`, `RoundingMinutes` 0, 6, 15 or 30). Still accepted in recipes; the two never disagree. `RoundingMinutes` is also what rounds the time of an agreement with entitlements |
| `ExpiringNoticeDays` | 0 to 365, default 30 |
| `ExpiringNotifiedUtc`, `HoursWarnings` | What the lifecycle already announced this period |
| `Properties` | Terms other modules keep on it |

`AgreementHandler` checks the name, dates, notice, hours (more than none and at most 100,000 when it covers hours) and rounding, and calls every `IAgreementTermsValidator`, for the editor and recipes alike. Only a draft can be deleted. **Copy as a draft** copies the terms, not the history.

## Admin UI and Permissions

| Menu or page | Routes | Permission |
|---|---|---|
| **Content > Agreements > Agreements** | `Admin/agreements`, `/create` (`?typeId=` from a type), `/edit/{id}`, `/clone/{id}`, `/renew/{id}`, `/lifecycle/{id}`, `/delete/{id}` | `ViewAccountAgreements` or more to list, `ManageAgreements` to change |
| **Content > Agreements > Types** | `Admin/agreements/types` | `ManageAgreementTypes` |
| Account page | Lists the account's agreements with the hours used, and **New agreement** | `ViewAccountAgreements` or more |
| Customer portal | `~/account/agreements`, `~/account/agreements/{id}` | Any signed-in member of the account (Account Members); no prices, costs or drafts |

| Permission | Allows |
|---|---|
| `ManageAgreements` | Manage agreements with accounts |
| `ViewAgreements` | View agreements with accounts and their hours (implied by `ManageAgreements`) |
| `ViewAccountAgreements` | View agreements of the accounts one looks after (implied by `ViewAgreements`). The accounts come from an `IAccountScopeService`, which no module registers yet: see [Account scope](references/entitlements-coverage-and-lifecycle.md#account-scope) |
| `ManageAgreementTypes` | Manage agreement types |
| `RenewAgreements` | Renew, amend and top up agreements |
| `ViewAgreementFinancials` | View agreement prices, costs and profitability |

Administrator gets all of them. Someone without `ViewAgreementFinancials` can still save an agreement: its prices are kept.

The editor has the cards **General**, **Entitlements** (or **Covered hours** on one made before entitlements), **Coverage**, **Recurring lines**, **Lifecycle**, and those other modules add with a `DisplayDriver<Agreement>` (Tickets' **Tickets**, Work Orders' **Visits**, Agreement Billing's **Billing**). The status changes only with the **Lifecycle** card's buttons: **Activate**, **Send for signature**, **Mark as signed**, **Suspend**, **Resume**, **Cancel agreement**.

## Recipes and Deployment

| Step | Entries key | Deployment step |
|---|---|---|
| `AgreementTypes` | `AgreementTypes` | **Agreement types** |
| `Agreements` | `Agreements` | **Agreements** |
| `AgreementAmendments` | `AgreementAmendments` | **Agreement amendments** |

Entries match by `ItemId`. An import over an agreement the site already has changes its terms, not what happened to it here (status, signature, suspensions, closed periods, purchases, renewal). Enums are written as names, dates as `yyyy-MM-dd`, and `Amount` of an `Hours` entitlement in **minutes**. `AgreementAmendments` imports the record of past amendments (`AgreementId` and `Reason` required, `Sequence`, `EffectiveDate`, `Changes`); it doesn't change the agreement.

```json
{
  "steps": [
    {
      "name": "AgreementTypes",
      "AgreementTypes": [
        {
          "Name": "Gold support",
          "Kind": "RecurringService",
          "TermMonths": 12,
          "RoundingMinutes": 15,
          "Currency": "USD",
          "Entitlements": [
            {
              "Name": "Included hours",
              "Kind": "Hours",
              "Amount": 600,
              "Period": "Month",
              "OverageRate": 150,
              "Rollover": { "Mode": "CarryCapped", "CapPercent": 50, "ExpiresAfterPeriods": 1 }
            }
          ],
          "Additions": [
            { "Description": "Gold support", "Quantity": 1, "UnitPrice": 900, "Frequency": "Month", "Timing": "Advance", "ProRata": "Daily" }
          ],
          "CoverageRules": [ { "Include": true } ],
          "RenewalPolicy": { "AutoRenew": true, "UpliftPercent": 3, "TermMonths": 12 }
        }
      ]
    },
    {
      "name": "Agreements",
      "Agreements": [
        {
          "ItemId": "4agr0000000000000000000001",
          "Name": "Gold support",
          "Status": "Active",
          "Kind": "RecurringService",
          "AccountId": "4d33nzx1h8tcms96qw9qsjn9xj",
          "StartDate": "2026-11-01",
          "EndDate": "2027-10-31",
          "TimeZoneId": "America/New_York",
          "ExpiringNoticeDays": 30,
          "Entitlements": [ { "Id": "hours", "Name": "Included hours", "Kind": "Hours", "Amount": 600, "Period": "Month" } ],
          "CoverageRules": [
            {
              "Include": true,
              "SubjectFilters": [ { "Kind": "Desk", "Values": [ "49vyvps9npqdzz9mz7xfwqgdzx" ] } ]
            }
          ],
          "Properties": {
            "TicketAgreementTerms": { "ServiceLevelPolicyId": "47bpbxt94eb7qbn8wjb9rg9eb3" }
          }
        }
      ]
    }
  ]
}
```

With Content Transfer on, the **Agreements** import target loads agreements from a file, one row per entitlement, and activates each one it creates.

Import the account (a `Content` step) and any desks or policies the terms name before this step.

## Hours Used and Left

`GetEntitlementBalancesAsync(agreement, date)` gives one `EntitlementBalance` per entitlement (allowance, carried in, purchased, used, left, overage). `GetBalanceAsync` below is the balance of the hours.

`IAgreementBalanceService.GetBalanceAsync(agreement, date = null)` finds the period that holds the day (the whole agreement for a block, the calendar month in its time zone for an allowance), asks every `IAgreementUsageProvider` for `AgreementUsage` entries (`Source`, `SourceRef`, `Description`, `UserId`, `UserName`, `StartUtc`, `Minutes`), rounds each entry up and returns `AgreementBalance`: `PeriodStart`, `PeriodEnd`, `CoveredMinutes`, `UsedMinutes`, `LeftMinutes`, `OverageMinutes` (billable: work goes on past the cover), `UsedShare` and `Entries`. `ListInForceAsync(accountId, date = null)` returns an account's agreements in force on a day.

| Provider | Counts |
|---|---|
| `TicketAgreementUsageProvider` (Tickets + Time Tracker) | Time logged in a desk's ticket stage on tickets charged to the agreement, not the "not billed" stage, not non-billable tickets |
| `WorkOrderAgreementUsageProvider` (Work Orders) | Billable labor of completed work orders |

Usage counts against an entitlement by its `Unit` (`Minutes`, `Money`, `Incidents`); Tickets also reports one incident per ticket solved under an agreement with an Incidents entitlement. Three days after a period ends it is closed for good, and later work counts in the next one. How entitlements, coverage, renewals, amendments, top-ups and closed periods work is in [references/entitlements-coverage-and-lifecycle.md](references/entitlements-coverage-and-lifecycle.md).

## Lifecycle, Observers and Notifications

- The **Agreements** background task (hourly at minute 10) runs `AgreementLifecycle`: it closes the periods that are over; an active agreement past its end is renewed when it renews on its own, otherwise becomes `Expired`; one within its notice calls `IAgreementObserver.OnExpiringAsync` once; one whose used hours pass 80% and 100% (`AgreementsConstants.WarningPercents`) calls `OnHoursUsedAsync(agreement, percent, balance)` once each, starting again each period. The **Agreement notices** task (every two minutes) tells an observer that failed again, so observers hear of every change at least once: do nothing the second time.
- With `OrchardCore.Notifications` on, `AgreementAccountManagerNotifier` tells the account's manager (`AccountTeamPart.OwnerStaffId`, through the staff directory, to their user) with the notification types `AgreementHours` (**Agreement hours**) and `AgreementEnding` (**Agreements ending**).

## Workflows and Data

| Activities (category Agreements) | |
|---|---|
| Events | **Agreement Created**, **Updated**, **Deleted**, **Status Changed**, **Activated**, **Suspended**, **Expiring**, **Expired**, **Renewed**, **Amended**, **Threshold Reached** (`Percent`), **Exhausted**, **Topped Up**, **Milestone Billable**, and **Agreement Type Created**, **Updated**, **Deleted**. Input `AgreementId`, `Number`, `Name`, `Status`, `Kind`, `AccountId`, `StartDate`, `EndDate`, `VersionNumber`; correlated by the agreement's id |
| Tasks | **Change Agreement Status**, **Renew Agreement**, **Top Up Agreement**. They act for the signed-in user, or for the site when nobody is signed in: check who calls a public workflow first |

With Data Pipelines Core, the **Agreements** data source has the agreement register, types, amendments and balances (`ViewAgreements`) and the recurring lines (`ViewAgreementFinancials`). With AI Agent on, the read-only tool `getAgreementBalance` and the record kind `agreement` answer questions. Audit Trail has the category **Agreements**.

## Reports on Hours

With the Reports feature on (`AgreementReportsStartup`), two reports under **Reports > Billing and usage** need `ViewAgreements`, with an **Agreement** filter:

- **Agreement usage**: covered, used, left and over per agreement, share used (colored from 80% and at 100%), the day the hours ran out or are expected to (`AgreementBurnDown.ProjectRunOut`), and where the hours went by usage provider.
- **Agreement burn-down**: hours left at the end of each day against an even pace, for the chosen agreement or the six that used the most.

Tickets adds **Account health** (under **Executive**) with each account's agreement hours used. See `orchardcore-tickets`.

## Extending Agreements

| Seam | Register with | Use it to |
|---|---|---|
| Terms in `Properties` + `DisplayDriver<Agreement>` | `services.AddDisplayDriver<Agreement, T>()` | Add your panel to the editor |
| `IAgreementTermsValidator` | `services.TryAddEnumerable(ServiceDescriptor.Scoped<IAgreementTermsValidator, T>())` | Return `ValidationResult`s for your terms; runs for the editor and recipes. Override `GetAmounts(agreement)` when your terms have prices, so the agreement must name a `Currency` |
| `IAgreementUsageProvider` (`Name`, `ListAsync(agreement, fromUtc, toUtc)`) | `services.TryAddEnumerable(ServiceDescriptor.Scoped<IAgreementUsageProvider, T>())` | Report time your module spent under an agreement |
| `IAgreementObserver` (`OnExpiringAsync` and `OnHoursUsedAsync` required; `OnStatusChangedAsync`, `OnRenewedAsync`, `OnAmendedAsync`, `OnPeriodClosedAsync`, `OnThresholdReachedAsync`, `OnToppedUpAsync`... by default nothing) | `services.AddScoped<IAgreementObserver, T>()` | Act on a change |
| `IAgreementPartDescriber` | `services.AddAgreementPartDescriber<T>()` | Say in words what changed of your terms (amendments) and what they promise (`DescribeTermsAsync`, shown in a signed proposal) |
| `IAgreementKind`, `ICoverageSubjectFilter`, `IAdditionQuantitySource` | `AddAgreementKind`, `AddCoverageSubjectFilter<T>()`, `AddAdditionQuantitySource<T>()` | A kind, a coverage criterion, a counted quantity (Accounts registers `AccountContacts`) |
| `ICatalogEntryHandler<Agreement>` | `TryAddEnumerable` | Keep your records in step |

```csharp
public sealed class InspectionAgreementTerms
{
    public int VisitsPerYear { get; set; }
}

public sealed class InspectionAgreementTermsValidator : IAgreementTermsValidator
{
    public Task<IReadOnlyList<ValidationResult>> ValidateAsync(Agreement agreement, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ValidationResult> results =
            agreement.TryGet<InspectionAgreementTerms>(out var terms) && terms.VisitsPerYear is < 0 or > 365
                ? [new ValidationResult("Visits per year must be between 0 and 365.", [nameof(InspectionAgreementTerms.VisitsPerYear)])]
                : [];

        return Task.FromResult(results);
    }
}

public sealed class InspectionAgreementUsageProvider : IAgreementUsageProvider
{
    private readonly IInspectionStore _inspections;

    public InspectionAgreementUsageProvider(IInspectionStore inspections)
    {
        _inspections = inspections;
    }

    public string Name => "Inspections";

    public async Task<IReadOnlyList<AgreementUsage>> ListAsync(Agreement agreement, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default)
    {
        var visits = await _inspections.ListCompletedAsync(agreement.ItemId, fromUtc, toUtc, cancellationToken);

        return [.. visits.Select(visit => new AgreementUsage
        {
            Source = "Inspection",
            SourceRef = visit.Id,
            Description = visit.Title,
            UserId = visit.InspectorId,
            EntryId = visit.Id,
            StartUtc = visit.StartedUtc,
            Minutes = visit.Minutes,
        })];
    }
}

// Startup:
// services.TryAddEnumerable(ServiceDescriptor.Scoped<IAgreementTermsValidator, InspectionAgreementTermsValidator>());
// services.TryAddEnumerable(ServiceDescriptor.Scoped<IAgreementUsageProvider, InspectionAgreementUsageProvider>());
```

`IInspectionStore` stands for your module's own store.

## Consumers

| Module | Terms | What it does |
|---|---|---|
| Tickets | `TicketAgreementTerms { DeskIds, TicketTypes, ServiceLevelPolicyId }`, **Tickets** panel; coverage filters `Desk`, `TicketType`, `Category` | A new ticket with an account takes the agreement the coverage service picks (before the site's agreements were given rules, the earliest whose ticket terms cover it); its policy comes first; time on tickets counts against the hours. See `orchardcore-tickets`. |
| Work Orders | `WorkOrderAgreementTerms`, **Visits** panel | Visit schedules create work orders; billable labor counts against the hours. See `orchardcore-work-orders`. |

## Troubleshooting

| Symptom | Check |
|---|---|
| Agreement not applied to new tickets | Not `Active`, outside its period, no coverage rule matches (one without rules covers nothing), or the ticket has no account. |
| Balance shows no used hours | No usage provider (enable Time Tracker for tickets), or time was logged in a non-billed stage. |
| Can't delete an agreement | Only drafts can be deleted; cancel it instead. |
| No expiry or 80% notifications | The **Agreements** background task is off, Notifications is off, or the account has no manager with a user. |
| Prices refused | `Currency` is missing, or the feature that bills priced top-ups or milestones (Agreement Billing) is off. |
| It renewed again after its renewal was canceled | It doesn't: canceling a renewal that hasn't started turns **Renew on its own at its end** off on the agreement. |
| Recipe refused an agreement | `Currency` is missing on an agreement with amounts (recurring lines, milestones, a Money entitlement, an overage rate, a top-up price, or Work Orders' `PricePerVisit`), hours over 100,000 or none with a covering kind, rounding not 0/6/15/30, end before start, notice over 365 days, or a terms validator refused it. |

Related skills: `orchardcore-agreement-billing`, `orchardcore-proposals`, `orchardcore-accounts`, `orchardcore-tickets`, `orchardcore-work-orders`, `orchardcore-time-tracker`, `orchardcore-service-levels`, `orchardcore-reports`.
