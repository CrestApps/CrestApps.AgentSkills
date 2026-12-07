---
name: orchardcore-payroll
description: Skill for the CrestApps Orchard Core Payroll module (CrestApps.OrchardCore.Payroll) with Pay Setup, Multiple Employers, US and Canada Payroll Filings, Garnishments, My Pay and Payroll AI Tools. Covers the company's own payroll, pay schedules and pay codes, employers with tax registrations and assigned rates, permissions per employer, pay profiles with protected tax ids, elections and net pay splits, the calculation engine, IPayInputSource, pay runs approved through Approvals and paid by check or ACH (bank file or Plaid Transfer), voids, income tax with US state and local taxes through Taxation, liabilities, Payroll tax forms (941, 940, 945, W-2, 1099-NEC, T4, RL-1), year end, garnishments, the journal, data sets, workflows and recipe steps. Use this skill when requests mention payroll, pay runs, paychecks, pay stubs, withholding, garnishments, W-2 or T4. Strong matches include PayRun, PayStatement, EmployeePayProfile, EmployerTaxValue, IPayRunService, IPayrollCompanyService and PayrollPermissions.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Payroll

You are an Orchard Core expert. Generate accurate setup, recipes and extension code for the CrestApps Payroll module. Payroll calculates and prepares pay; the business deposits taxes and files returns. Taxes on income belong to Taxation's **Income Tax** feature (`orchardcore-taxation`), bank accounts, checks and direct deposit to Banking (`orchardcore-banking`), the approval of a pay run to Approvals (`orchardcore-approvals`), and people and their pay rates to Staff (`orchardcore-staff`).

## Guidelines

- Install `CrestApps.OrchardCore.Payroll` (and `CrestApps.OrchardCore.Banking` to pay by deposit or check) in the web/startup project. Your own modules reference `CrestApps.OrchardCore.Payroll.Abstractions` (models, managers, `AddPayCodeKind`, `AddPayInputSource`, `AddPaySetupUsage`) or `CrestApps.OrchardCore.Payroll.Core` (stores, engine, filings), never the module project.
- Payroll never references Workforce: the time clock depends on **Pay Setup** and hands hours to pay runs as an `IPayInputSource`.
- Never read or write payroll documents directly. Use the managers (`IEmployerManager`, `IPayProfileManager`, `IPayRunManager`, ...) and services (`IPayRunService`, `IPayProfileService`), which hold locks, keep accumulators consistent and tell observers.
- Authorize per employer with `IPayrollScopeService` (`GetScopeAsync`, `AuthorizeAsync(user, permission, employerId)`), never with a plain `AuthorizeAsync` on the global permission.
- Never log, return or export a tax id or a bank account number. `TaxId` is a `ProtectedValue`; read it only through `IPayProfileService.RevealTaxIdAsync`, which records the read.
- Pay calculation is pure: an `IPayCalculationStep` fills the context's lines and keeps nothing.
- All recipe JSON is wrapped in `{ "steps": [...] }`. All C# classes are `sealed`, except view models.

## Features

| Feature | ID | Depends on |
|---|---|---|
| Pay Setup | `CrestApps.OrchardCore.Payroll.PaySetup` | none (Workforce Time Clock and Payroll turn it on) |
| Payroll | `CrestApps.OrchardCore.Payroll` | Pay Setup, `CrestApps.OrchardCore.Staff`, `CrestApps.OrchardCore.Staff.Compensation`, `CrestApps.OrchardCore.Approvals`, Addresses, `CrestApps.OrchardCore.Taxation.IncomeTax`, `CrestApps.OrchardCore.Taxation.TaxForms` |
| Multiple Employers | `CrestApps.OrchardCore.Payroll.MultipleEmployers` | Payroll (UI only: employer pickers, filters and badges, **Payroll > Management > Employers**) |
| United States Payroll Filings | `CrestApps.OrchardCore.Payroll.UnitedStates` | Payroll, `CrestApps.OrchardCore.Taxation.IncomeTax.UnitedStates` |
| Canada Payroll Filings | `CrestApps.OrchardCore.Payroll.Canada` | Payroll, `CrestApps.OrchardCore.Taxation.IncomeTax.Canada` |
| Garnishments | `CrestApps.OrchardCore.Payroll.Garnishments` | Payroll |
| My Pay | `CrestApps.OrchardCore.Payroll.SelfService` | Payroll |
| Payroll AI Tools | `CrestApps.OrchardCore.Payroll.AI` | Payroll, AI Services |

Payroll lights up more when other features are on: Banking (employer funding account, deposit blockers), Banking's **Direct Deposit** and **Checks** (payment methods), Plaid's **Plaid Transfer** (sends the ACH batches Direct Deposit writes), Teams (ledger code and work site jurisdictions), Notifications, Audit Trail, Workflows, Webhooks, Reports, Calendars, Data Pipelines and CrestApps Recipes.

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.Payroll",
        "CrestApps.OrchardCore.Payroll.UnitedStates",
        "CrestApps.OrchardCore.Payroll.Garnishments",
        "CrestApps.OrchardCore.Payroll.SelfService",
        "CrestApps.OrchardCore.Banking.Checks",
        "CrestApps.OrchardCore.Banking.DirectDeposit"
      ],
      "disable": []
    }
  ]
}
```

## Admin menu

Payroll adds a top-level **Payroll** group (`PayrollAdminMenu`, `PaySetupAdminMenu`, `GarnishmentsAdminMenu`). Items appear only for users who hold the permission for at least one employer (the menu asks `IPayrollScopeService`, not a global permission).

| Location | Shown with |
|---|---|
| **Payroll > Pay Runs** | `ViewPayRuns` (any employer) |
| **Payroll > Garnishments** | `ManageGarnishments` (Garnishments feature) |
| **Payroll > Liabilities and Filings > Liabilities / Filings / Year End** | `ManagePayrollFilings` |
| **Payroll > Management > Company** (without Multiple Employers) or **Payroll > Management > Employers** (with it) | `ManagePayrollSettings` |
| **Payroll > Management > Pay Schedules / Pay Codes** | `ManagePaySetup` |
| **Settings > Payroll** (group `payroll`) | `ManagePayrollSettings` |
| **Commerce > Taxation > Income Tax Rules** | `ManageIncomeTaxRules` (Taxation) |
| **Commerce > Taxation > Tax Forms** | `ManageTaxForms` (Taxation's Tax Forms, where Payroll's forms are edited) |

There is no employees list: a person's pay profiles are the **Payroll** card in the **Pay** section of their staff profile (**Staff > All Staff**). My Pay is linked from **Staff > My Profile** and at `~/Admin/my-pay`.

## Permissions

`PayrollPermissions` (Abstractions). Every permission in `PayrollPermissions.PerEmployer` also exists per employer (`PayrollPermissionTemplates.For(permission, employerId)`, named `{Permission}_{employerId}`); with Multiple Employers on, `PayrollEmployerPermissionProvider` lists them, so the role editor shows a group per employer such as **Payroll: Contoso**.

| Permission | Allows |
|---|---|
| `ManagePaySetup` | Pay schedules and pay codes |
| `ManagePayrollSettings` | Employers, registrations, ledger codes, tax setup, settings (security critical) |
| `ViewPayProfiles` / `ManagePayProfiles` | See or change pay profiles, pay items, elections |
| `ViewTaxIds` | See a full tax id; every view is recorded (security critical) |
| `ManageGarnishments` | Garnishment orders |
| `PreparePayRuns`, `ApprovePayRuns`, `ProcessPayRuns` (security critical), `VoidPayStatements` | Each step of a pay run; each implies `ViewPayRuns` |
| `ViewPayRuns` | Runs and their statements |
| `ViewPayrollReports` / `ExportPayrollData` (security critical) | Reports and data sets; exports |
| `ManagePayrollFilings` | Liabilities, deposits, filings, year end |
| `ViewPayOfManagedStaff` | A manager sees the pay of staff they manage (not per employer) |
| `ViewOwnPay`, `ManageOwnPayDetails` | One's own pay; one's own elections and net pay split |

Pay pages carry `[ConfirmPassword]`: the user retypes their password, then pay pages open for 10 minutes. The recipe **Payroll: sample roles** (`PayrollSampleRoles`) adds Payroll administrator, Payroll clerk and Payroll approver roles.

## Pay Setup

- **Pay schedules** (`PaySchedule`, `IPayScheduleManager`): `Frequency` (`Weekly`, `Biweekly`, `FourWeekly`, `SemiMonthly`, `Monthly`, `Quarterly`, `Yearly`), `AnchorDate`, `SecondPeriodStartDay`, `WeekStart` (overtime week), `PayDateRule`, `PayDateOffsetDays`, `FirstPayDay`, `SecondPayDay`, `NonBusinessDayShift` (`Before`, `After`, `None`), `ApprovalLeadDays`, `ExtraPayPeriod` (`Standard` or `DivideByPayDates`). `PeriodOn(date)`, `WeekOf(date)` and `PayDateFor(periodEnd, isBusinessDay)` are pure.
- **Pay codes** (`PayCode`, `IPayCodeManager`, codes upper case and unique): `Code`, `Name`, `Class` (`Earning`, `Deduction`, `EmployerContribution`, `ImputedIncome`, `Reimbursement`, `Memo`), `Kind` (open string, built-ins in `PayCodeKinds`), `Multiplier`, `PremiumPerHour`, `ExportCode`, `Enabled`, and module settings in `Properties`. Pay Setup seeds `REG`, `OT`, `DT`, `PTO`, `PP`, `HOL`, `WKND`, `UNPAID`; Payroll adds `SAL`, `BONUS`, `COMM`, `TIPS`, `REIMB`, `LOAN` (and `TIPMU`, `CTIPS`); Garnishments adds `GARN`.
- A schedule or code in use can't be deleted (turn it off). Payroll's **Calculation**, **Taxes**, **Limits** and **Rules** cards on the pay code editor (`PayrollPayCodeDisplayDriver`, for `ManagePayrollSettings` of every employer) store `PayrollPayCodeSettings` (`Calculation`, `BaseCodeIds`, `TaxTreatment` per income tax category, `Supplemental`, `CountsInRegularRate`, `CountsAsHoursWorked`, `InRetroPay`, `PeriodLimit`, `YearLimits`, `LifetimeLimit`, `Priority`, `Arrears`, `Proration`, `FormBoxes`).

```csharp
// In a module Startup: a pay code kind of your own, and a record that keeps schedules and codes from being deleted.
services.AddPayCodeKind("Mileage", LocalizationSource.Create<Startup>("Mileage"));
services.AddPaySetupUsage<FleetPaySetupUsage>();
```

## The company and Multiple Employers

The Payroll feature is the company's own payroll. `IPayrollCompanyService.GetCompanyAsync()` returns the employer `PayrollSettings.CompanyEmployerId` names, or the oldest employer (`SetCompanyAsync(employerId)` changes it). **Payroll > Management > Company** (`CompanyController`, `ManagePayrollSettings`) edits it with the employer editor; its first save adds the employer and sets `CompanyEmployerId`. `PayRunCompanyEmployerHandler` and `PayProfileCompanyEmployerHandler` give a new run or profile the company as its `EmployerId` when nothing chose one, so the base editors never show an employer and a recipe, workflow or import may leave `EmployerId` out.

**Multiple Employers** (`CrestApps.OrchardCore.Payroll.MultipleEmployers`) is for a site that pays the people of more than one employer. It changes no data, only the UI:

- `PayrollEmployerOptions.MultipleEmployers` is set, pages name the employer of what they show, and the menu shows **Management > Employers** instead of **Company** (the company carries a **Your company** badge).
- `PayRunEmployerDisplayDriver` and `PayProfileEmployerDisplayDriver` add the employer picker (`PayrollEmployer_Edit`) and its row badge (`PayrollEmployerName_SummaryAdmin`).
- `PayrollEmployerFilterDisplayDriver` renders the employer picker of payroll filters: pages build `IDisplayManager<PayrollEmployerFilter>` with display type `Toolbar`, `Field` or `Card`; without the feature it renders nothing.
- `PayrollNewEmployerSettingsDisplayDriver` adds the **New Employers** card to **Settings > Payroll** (`DefaultCountryPack`, `DefaultCurrency`), and `PayrollEmployerPermissionProvider` lists each employer's permissions.

`PayrollMultipleEmployersMigrations` turns the feature on for a site that already has more than one employer.

## Employers, pay profiles and pay items

- **Employer** (`IEmployerManager`, a party kind `Employer`): `Name`, `LegalName`, `TaxId`, `Address`, `LogoPath`, `CountryPack`, `Currency` (a searchable list from `CurrencyCodes`, the shared ISO list in `CrestApps.OrchardCore.Abstractions`, namespace `CrestApps.OrchardCore.Currencies`), `FundingBankAccountId` (with Banking, an account owned by `PartyRef("Employer", id)`), signatory and contact, `Registrations` (`EmployerTaxRegistration`: `Jurisdiction`, `Agency`, `AccountId`, `DepositFrequency`, and the tax `Categories` it covers when the employer has several accounts in one jurisdiction, such as `IncomeTax` and `Unemployment`; no rates), `TaxValues` (see below), `WorkJurisdictions` (where its people work when their profile names no work site team or the team has none, such as `US-MI` and `US-MI-DETROIT`, so a one-location business needs no Teams), `Status`, `ClosedYears`. An employer in use (`IEmployerUsage`) can't be deleted.
- **Tax Registrations card** (`EmployerRegistrations_Edit`): starts empty and adds rows with **Add Registration**. **Jurisdiction**, **Deposits** and **Taxes** are dropdowns; the jurisdictions offered are Taxation's tax jurisdictions (**Commerce > Taxation > Jurisdictions**) and those of the income tax rules (such as `CA`, `CA-QC`). **Where people work** is a searchable multi-select of the same jurisdictions.
- **Assigned rates** (`Employer.TaxValues`, card **Assigned Rates**, `EmployerTaxValues_Edit`): the values agencies assign the employer for a tax whose income tax rule takes each payer's own value (`PayerValue`, see `orchardcore-taxation`), kept by the rule's `TaxCode` so they survive each year's new rule version. An `EmployerTaxValue` has a `TaxCode` and dated `Rates` (`DatedRate`: `EffectiveFrom`, `Rate`, a percent such as 2.7 or a multiplier such as 1.162); `RateOn(day)` gives the one in effect. The card lists those rules collected by the employer's registered jurisdictions that are in effect today or later, so a new registration's taxes appear only after a save, with **Add Rate** or **Add Multiplier** per tax; a tax the employer has rates for that no rule takes any more stays, marked unused, until its rates are removed. Registrations no longer carry rates: an `EmployerTaxRegistration.Rates` saved, exported or written in a recipe before is obsolete, read only to move it to `TaxValues` by the tax codes whose rules read it (the Payroll migration's `UpdateFrom11Async`, imports and saves); a rate no rule read is dropped with a logged warning.
- **EmployeePayProfile** (`IPayProfileManager`, one per staff member and employer, enforced by `PayProfileHandler`): pay schedule, `WorkerType` (`Employee`, `Contractor`), `OvertimeStatus`, `Status`, legal name and `HomeAddress`, work site team, `DefaultAllocation`, `Tipped`, `BackupWithholding`, protected `TaxId` with a keyed `TaxIdHash`, `Elections` (dated `TaxElection` rows, never edited; `ElectionOn(jurisdiction, day)`) and `Distribution` (`NetPayRow`s by `Method` `BankAccount` or `Check`, `Split` amount, percent or `Remainder`; the last row is the remainder). The staff profile offers **Add pay profile** until the person has one with every active employer the user manages.
- **What they're paid** is not on the profile: the rate or salary is on the staff member's **Pay** card (Staff Compensation, see `orchardcore-staff`), because time clocks, time off and labor costing read it too. The profile's read-only **Pay** card (`PayProfilePayDisplayDriver`, shape `PayProfilePay_Edit`) shows the pay type, the hourly rate or yearly salary in force and since when, and the next dated change, in the employer's currency, with **Change Pay** opening the staff member. It needs `ManageStaffPay` and a confirmed password (`StaffPayPrivacy`), says when nothing has started yet or that a contractor needs no rate, and is left out of My Pay.
- **Tax id hash key**: the HMAC key lives in the Payroll collection, protected by the tenant's data protection keys. When it is missing, `PayrollTaxIdHasher` makes it through the scope's own session in the same unit of work, so a recipe or import that hashes tax ids works on SQLite too.
- **Blockers**: `IPayProfileService.GetBlockersAsync` lists what keeps a profile from being paid: no schedule, tax id, net pay split or pay rate, and no election for a jurisdiction that has a tax in effect that reads one (the tax provider says which through `IIncomeTaxProvider.GetElectionJurisdictionsAsync`; when it can't tell, every jurisdiction). Banking adds unverified accounts. Add your own with `IPayProfileBlockerProvider`.
- **EmployeePayItem** (`IPayItemManager`): a standing amount or percent on a profile with dates, a goal, period and year limits, an employer match (`EmployerMatchPercent`, `EmployerMatchLimitPercent`) and arrears.
- `MayChangePayOfAsync` refuses a user changing their own pay unless **Settings > Payroll** allows it (`AllowChangingOwnPay`).

## Pay runs

`PayRun` (`IPayRunManager`, numbered from the `Payroll:PayRuns` series): one employer, a `Title`, a schedule or named people (`StaffMemberIds`, paid whatever their schedule; the editor offers **All staff on the pay schedule** or **Only the staff members I choose**), `Type` (`Regular`, `Supplemental`, `OffCycle`, `Final`, `Correction`, `Contractor`, `Reversal`, `Historical`), period, pay date and a status (`Draft`, `Calculating`, `Calculated`, `PendingApproval`, `Approved`, `Processing`, `Paid`, `PartiallyPaid`, `Failed`, `Canceled`).

| `IPayRunService` | Does |
|---|---|
| `OpenAsync` | Opens a run (once per employer, schedule, type and period) |
| `CalculateAsync(run, user, staffMemberIds)` | Draft `PayStatement` per active profile, under a distributed lock; a pending approval is cancelled |
| `SubmitAsync(run, user)` | Asks Approvals' `PayRunApproval` policy (approval type `PayRun`), scoped to the employer; the preparer may not approve unless `AllowPreparerToApprove`, read as the settings are at submit time (saved on the page, by the `Settings` step, a deployment or code) |
| `ProcessAsync(run, user)` | Numbers statements (`Payroll:PayStatements`), marks inputs consumed (`payrun:{runId}`), pays each payment through `IPayStatementPaymentMethod`, sets Paid, PartiallyPaid or Failed |
| `CancelAsync` | Cancels an open run and removes its drafts |
| `VoidStatementAsync(statement, user, reason)` | Stops payments, adds a reversing statement, releases inputs |
| `ReissuePaymentAsync(statement, index, user, reason)` | Stops a payment and pays it again |

A run saved without a title is named by `PayRunTitleHandler` (`PayRunTitles.Build`) from its type, period or pay date, schedule and people, such as "Pay for Nov 16 – Nov 29, 2026 (Weekly)" or "Final pay for Jane Doe, paid Dec 5, 2026"; a run from before titles shows as `Pay run {number}`. `PayRunPeopleHandler` refuses a run that names someone with no pay profile with its employer. **Payroll > Pay Runs** lists runs by title with the number as a badge.

With Banking's **Direct Deposit** on, net pay goes out as an ACH `Disbursement` from the employer's funding account (idempotency key `payroll:{statementId}:{index}`); with **Checks** on, as a paycheck whose voucher prints the statement in sections (earnings, taxes and deductions, net pay and its split). A deposit row without Direct Deposit is paid by check. The disbursement names only the method (`Ach`): on **Banking > Disbursements** the payroll clerk batches it by **Bank file (ACH)** or, with the **Plaid Transfer** feature on, by **Plaid Transfer (ACH)**, which sends each deposit straight to the person's bank and settles it from Plaid's transfer events (see `orchardcore-banking`). Nothing in Payroll changes for Plaid Transfer, but Direct Deposit must stay on, since it registers Payroll's deposit payment method. The calculation steps, pay inputs, accumulators, retro pay, tips and gross-up are in [references/pay-engine.md](references/pay-engine.md).

## Income tax

The taxes step maps each statement to Taxation's `IncomeTaxRequest` (registrations with their account ids and categories; `PayerValues`, the employer's `TaxValues` in effect on the pay date by tax code; home jurisdictions from `IPayrollHomeJurisdictionResolver`: the country, `{Country}-{Region}` and `{Country}-{Region}-{CITY}` such as `US-MI-DETROIT`, plus every Taxation jurisdiction the home address matches; work jurisdictions from the work site team, else the employer's `WorkJurisdictions`; elections, periods per year, regular and supplemental wages per income tax category from the pay codes' tax treatment, year-to-date totals) and maps `IncomeTaxLine`s back to tax lines. **Settings > Payroll** names the provider (`PayrollSettings.TaxProvider`); empty uses the only provider, or the only one besides the built-in income tax rules (`TaxTables`). With several engines and none named, nothing is withheld until one is chosen. Contractors have nothing withheld except backup withholding (`IncomeTaxCategories.ContractorWithholding`). Rules live under **Commerce > Taxation > Income Tax Rules**; Payroll never owns a rule. Run the `IncomeTaxUnitedStatesFederal2026` or `IncomeTaxCanada2026` recipe for the federal rules. A state that withholds by its guide's annualized method uses United States Income Tax's **State income tax (withholding certificate)** rule, with each person's state certificate as the state's election; a city tax is a flat rate rule with residency and an exclusive group (see `orchardcore-taxation`).

## Settings

`PayrollSettings` (**Settings > Payroll**, Settings step key `PayrollSettings`, cards **Separation of Duties**, **Calculation** and, with Multiple Employers, **New Employers**): `AllowPreparerToApprove`, `AllowChangingOwnPay`, `EmployeeReview` (people review their coming pay in My Pay before the run is submitted), `DefaultCountryPack`, `DefaultCurrency`, `TaxProvider`, `MinimumNetPay`, `MinimumHourlyWage` (of tipped people), `MaximumTipCredit` (the most tips that count an hour), `CompanyEmployerId`. `PayrollJournalSettings` (cards **Journal Accounts** and **Pay Code and Tax Accounts**) holds the journal's accounts. With Teams, `PayrollTeamSettings` (`LedgerCode`, `Jurisdictions`) is a **Payroll** card on the team editor.

```json
{
  "steps": [
    {
      "name": "Settings",
      "PayrollSettings": {
        "AllowPreparerToApprove": false,
        "AllowChangingOwnPay": false,
        "EmployeeReview": true,
        "DefaultCountryPack": "US",
        "DefaultCurrency": "USD",
        "TaxProvider": "",
        "MinimumNetPay": 0
      }
    }
  ]
}
```

## Recipes and deployment

| Step | Entries key | Matched by |
|---|---|---|
| `PaySchedules` | `Schedules` | id, then name |
| `PayCodes` | `Codes` | id, then code |
| `PayrollEmployers` | `Employers` | id, then name |
| `PayrollPayProfiles` | `Profiles` | `EmployeeNumber` or `StaffMemberId`, `EmployerName` or `EmployerId`, `PayScheduleName` |
| `PayrollPayItems` | `Items` | id; items name their `PayCode` |
| `PayrollGarnishments` | `Orders` | id (Garnishments) |
| `PayrollTaxDeposits` | `Deposits` | id |
| `PayrollFilings` | `Filings` | id |
| `PayrollPayHistory` | `Statements` | imports final statements into a historical run |

Each has a deployment step (**Pay Schedules**, **Pay Codes**, **Employers**, **Pay Profiles**, **Garnishment Orders**, **Tax Deposits and Filings**, **Pay History**). The sensitive ones fail closed without a user and write tax ids, case numbers or people's wage statements only when asked and permitted. Payroll's tax forms travel with Taxation's `TaxForms` step. Full samples, the shipped recipes (`PayrollSample`, `PayrollSampleRoles`, `PayrollScheduledRun`, `PayrollPayInputsExport`, `PayrollJournalExport`, `PayrollW2Efw2`, `PayrollT4Xml`, `PayrollUnitedStatesTaxForms`, `PayrollCanadaTaxForms`), `IPayHistoryImporter` and the data pipeline steps are in [references/payroll-recipes.md](references/payroll-recipes.md).

### Index tables

Payroll's index types carry the module's name so an app module with a `PayRunIndex` of its own never shares a table: `PayrollPayScheduleIndex`, `PayrollPayCodeIndex`, `PayrollEmployerIndex`, `PayrollPayProfileIndex`, `PayrollPayItemIndex`, `PayrollPayStatementIndex`, `PayrollPayStatementLineIndex`, `PayrollPayRunIndex`, `PayrollPayRunInputIndex`, `PayrollTaxDepositIndex`, `PayrollGarnishmentOrderIndex` and `PayrollFilingIndex`, in tables such as `Payroll_PayrollPayRunIndex`. The Pay Setup (`UpdateFrom1`), Payroll (`UpdateFrom10`) and Garnishments (`UpdateFrom1`) migrations copy the rows of the old tables (`Payroll_PayRunIndex` and so on) and drop them. Query these names, never the old ones.

## Extension points

| Contract | Register | Purpose |
|---|---|---|
| `IPayInputSource` | `services.AddPayInputSource<T>()` | Hand hours or amounts to pay runs |
| `IPaySetupUsage` | `services.AddPaySetupUsage<T>()` | Keep schedules and codes your records use |
| `IPayCalculationStep` | `TryAddEnumerable` scoped | Add a calculation step (`Order`), or replace one with the same order |
| `IPayProfileBlockerProvider` | `TryAddEnumerable` scoped | Add what keeps a profile from being paid |
| `IPayStatementBalanceSource` | `services.AddPayStatementBalanceSource<T>()` | Balances printed on statements |
| `IPayStatementPaymentMethod` | scoped | Pay a `NetPayMethod` |
| `IPayrollFilingForm` | `services.AddPayrollFilingForm<T>()` | A return or slip in code; a Taxation tax form of the same name takes its place |
| `IPayrollHomeJurisdictionResolver` | replace the scoped service | Where a person lives, as jurisdiction codes, on a day (`ResolveAsync(profile, on)`) |
| `IPayHistoryImporter` | built in | Import another system's final statements from code |
| `IEmployerUsage` | scoped | Keep employers your records name |
| `IPayRunObserver`, `IPayStatementObserver`, `IPayProfileObserver`, `IPayrollFilingObserver`, `IGarnishmentObserver` | `TryAddEnumerable` scoped | React after changes are saved |
| `AddPayrollFormBox(name, displayName)` | extension | A form field a pay code can report to, besides the fields of Payroll tax forms whose **Pay codes report to it** is on |

```csharp
using CrestApps.OrchardCore.Payroll.Models;
using CrestApps.OrchardCore.Payroll.Services;

public sealed class MileagePayInputSource : IPayInputSource
{
    private readonly IMileageLogStore _logs;

    public MileagePayInputSource(IMileageLogStore logs)
    {
        _logs = logs;
    }

    public string SourceKind => "MileageLog";

    public async Task<IReadOnlyList<PayInput>> GetInputsAsync(PayInputQuery query, CancellationToken cancellationToken = default)
    {
        var logs = await _logs.ListApprovedAsync(query.PeriodStart, query.PeriodEnd, query.StaffMemberIds, query.IncludeConsumed, cancellationToken);

        return logs.Select(log => new PayInput
        {
            SourceKind = SourceKind,
            SourceId = log.Id,
            StaffMemberId = log.StaffMemberId,
            PayScheduleId = query.PayScheduleId,
            PeriodStart = query.PeriodStart ?? log.Date,
            PeriodEnd = query.PeriodEnd ?? log.Date,
            PayCodeId = log.PayCodeId,
            Date = log.Date,
            Amount = log.Amount,
            Consumed = log.ConsumedBy is not null,
        }).ToList();
    }

    // consumerId is "payrun:{runId}" or "pipeline:{runId}"; a void releases what a run took.
    public Task MarkConsumedAsync(string consumerId, IReadOnlyCollection<string> sourceIds, CancellationToken cancellationToken = default)
        => _logs.MarkConsumedAsync(consumerId, sourceIds, cancellationToken);

    public Task ReleaseAsync(string consumerId, IReadOnlyCollection<string> sourceIds, CancellationToken cancellationToken = default)
        => _logs.ReleaseAsync(consumerId, sourceIds, cancellationToken);
}

// services.AddPayInputSource<MileagePayInputSource>();
```

Built-in sources: Workforce's locked timesheets, Workforce Time Off payouts (`TimeOffPayout`), Point of Sale declared tips (`RegisterShift`) and Orders commissions (`Order`).

## Workflows, notifications, webhooks and reports

- **Events**: Pay Run Opened, Calculated, Submitted, Approved, Rejected, Processed, Paid, Failed, Canceled; Pay Statement Issued and Voided; Pay Profile Changed; Payroll Filing Prepared, Filed, Amended; Payroll Year Closed, Reopened; Tax Deposit Recorded; Garnishment Order Created, Withheld, Remittance Voided, Order Completed.
- **Tasks**: Open Pay Run, Add Pay Input, Calculate Pay Run (outcome `Blocked` when a person has a blocker; `IncludeTotals` writes Gross, Net and CashNeeded only for a user who may view the employer's reports), Submit Pay Run for Approval, Approve Pay Run, Reject Pay Run, Process Pay Run (`Paid`, `PartiallyPaid`, `Failed`). The `PayrollScheduledRun` recipe adds a disabled workflow that opens, calculates and submits each period's run.
- **Notification types**: `PayStatementReady`, `PayDetailsChanged`, `PayReviewRequested`, `PayReviewQuestioned`, `TaxFormReady`, `DepositReturned`, `BankAccountChanged`; none carries an amount or account number.
- **Webhooks**: `payroll.payrun.approved`, `payroll.payrun.processed`, `payroll.statement.issued`, `payroll.statement.voided` (no amounts).
- **Data source** `Payroll` (Data Pipelines Core): Pay inputs (`PayInputs`), Employees (`PayrollEmployees`), Pay runs, Pay statements, Earnings, Deductions, Taxes, Employer contributions, Payments of net pay, Year-to-date balances, Journal entries, Tax liabilities, Garnishments, and with the filings features W-2 wage records and T4 slips. Readers see only the employers in their `ViewPayrollReports` or `ExportPayrollData` scope.
- **Reports** (with Reports on): Payroll Register, Payroll Summary, Cash Requirement, Deductions and Contributions, Labor Distribution, Year-to-date Earnings; dashboard widgets Payroll Cash Requirement and Payroll Summary.
- **Calendars**: the `Payroll.PayDates` source. **Audit Trail**: category **Payroll**. **Personal data**: profiles and final statements are exported, never anonymized.

Filings, Payroll's tax forms, year end, garnishments, My Pay and the AI tools are in [references/filings-garnishments-and-self-service.md](references/filings-garnishments-and-self-service.md).

## Troubleshooting

| Symptom | Check |
|---|---|
| No **Payroll** menu | The user holds no payroll permission for any employer; the menu asks the payroll scope, not a global permission |
| No employer picker or **Employers** menu | Multiple Employers is off: the site pays only the company (**Payroll > Management > Company**) |
| A person is asked for an election no tax uses | The tax provider can't say which jurisdictions read elections (`GetElectionJurisdictionsAsync` returns `null`), or no provider is chosen |
| A custom SQL query finds no payroll rows | It reads the old table names; use `Payroll_PayrollPayRunIndex` and the other module-named tables |
| Nothing withheld, warning "no provider" | Income Tax rules not imported for the employer's registered jurisdictions, or several tax engines on and the **Tax provider** setting of **Settings > Payroll** empty |
| **Submit for approval** disabled | The run isn't calculated or a profile has blockers; recalculating cancels a pending approval |
| Preparer can't approve their own run | By design; turn on `AllowPreparerToApprove` |
| Deposit paid by check | Banking's Direct Deposit is off (also when Plaid Transfer is on), or the employer has no funding account |
| A tax's rate isn't on **Assigned Rates** | Save the company after adding the registration; only rules that take each payer's own value (`PayerValue`) and are collected by a registered jurisdiction are listed |
| Warning "... was not worked out: the payer has no rate for ..." | The rule takes each payer's rate and has no default `Rate`: add the rate under **Assigned Rates** |
| Can't delete a pay code, schedule or employer | It is in use (`IPaySetupUsage`, `IEmployerUsage`, pay profiles or items); disable it |
| Run can't be opened or voided | The year is closed (`Employer.ClosedYears`); reopen the year |
| Pay inputs missing from a run | Timesheet not locked, input already consumed by another run or pipeline, or wrong schedule or period |
| Canadian employee blocked | No province of employment on the work site team's **Payroll** card |
| No city tax withheld | The home city doesn't give the rule's jurisdiction code (`US-MI-DETROIT`), no work jurisdiction is known (no team jurisdictions and no employer `WorkJurisdictions`), or the employer isn't registered in the city |
