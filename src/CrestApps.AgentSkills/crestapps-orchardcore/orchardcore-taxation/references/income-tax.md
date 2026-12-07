# Income tax

Income Tax (`CrestApps.OrchardCore.Taxation.IncomeTax`) depends only on Tax Tables. It never references Commerce or Payroll: Payroll's taxes step maps a pay statement to an `IncomeTaxRequest` and the result back to tax lines, and keeps accumulators, liabilities, filings and year end.

## The request and the result

| `IncomeTaxRequest` member | Carries |
| --- | --- |
| `PayerId`, `EarnerId` | Ids for a provider that keeps its own records |
| `RegisteredJurisdictions`, `Registrations` | Where the payer is registered; each `IncomeTaxRegistration` (`Jurisdiction`, `AccountId`, and the tax `Categories` it covers when the payer has several accounts in one jurisdiction; a registration's jurisdiction counts as registered too) |
| `PayerValues` | The values agencies assigned the payer, in effect on the pay date, by tax code (`IncomeTaxPayerValue`: `TaxCode`, `Value`): an unemployment insurance rate, Quebec's health services fund rate, a reduced EI multiplier. A rule with a `PayerValue` reads the one of its `TaxCode` |
| `IncomeKind`, `ContractorWithholding` | `Employment`, `Contractor`, `Pension`, `Other`; whether a contractor is withheld on |
| `HomeJurisdictions`, `WorkJurisdictions` | Such as `CA`, `CA-ON`, or `US`, `US-MI`, `US-MI-DETROIT` (a city is `{Country}-{Region}-{CITY}`, upper case, letters and digits only) |
| `Elections` | `IncomeTaxElection` (`Jurisdiction`, `Values`) in effect |
| `PayDate`, `PeriodsPerYear`, `Currency` | When, how often, in what |
| `Income`, `SupplementalIncome`, `SupplementalMethod` | Regular and supplemental income per tax category; `Aggregate` or `Flat` |
| `RegularIncomePerPeriod` | For a payment with no regular income of its own (a bonus alone) |
| `YearIncome`, `YearSupplementalIncome` | Year to date before this payment |
| `TaxesToDate` | `IncomeTaxToDate` per tax code (`YearTaxableIncome`, `YearTax`, `PeriodTaxableIncome`, `PeriodFlatIncome`) |

`IncomeTaxLine`: `TaxCode`, `Name`, `Jurisdiction`, `CollectedBy`, `Category`, `Payer` (`Employee`, `Employer`), `TaxableIncome`, `FlatIncome`, `Amount`.

Income tax categories are an open list (`IncomeTaxCategories`: `IncomeTax`, `SocialInsurance`, `Unemployment`; United States adds `ContractorWithholding`, Canada adds `InsurableEarnings`). Add one with `services.AddIncomeTaxCategory(name, displayName)`.

## Another tax engine

```csharp
using System.Text.Json.Serialization;
using CrestApps.OrchardCore.Taxation.Services;
using OrchardCore.Localization;

public sealed class VendorIncomeTaxProvider : IIncomeTaxProvider
{
    private static readonly LocalizationSource _displayName = LocalizationSource.Create<VendorIncomeTaxProvider>("Vendor payroll tax engine");

    private readonly IVendorTaxClient _client;

    public VendorIncomeTaxProvider(IVendorTaxClient client)
    {
        _client = client;
    }

    public string Name => "Vendor";

    [JsonIgnore]
    public LocalizationSource DisplayName => _displayName;

    public async Task<IncomeTaxResult> CalculateAsync(IncomeTaxRequest request, CancellationToken cancellationToken = default)
    {
        var result = new IncomeTaxResult();

        foreach (var tax in await _client.CalculateAsync(request, cancellationToken))
        {
            result.Lines.Add(new IncomeTaxLine
            {
                TaxCode = tax.Code,
                Name = tax.Name,
                Jurisdiction = tax.Jurisdiction,
                Category = tax.Category,
                Payer = tax.EmployerPaid ? IncomeTaxPayer.Employer : IncomeTaxPayer.Employee,
                TaxableIncome = tax.Wages,
                Amount = tax.Amount,
            });
        }

        return result;
    }
}

// services.TryAddEnumerable(ServiceDescriptor.Scoped<IIncomeTaxProvider, VendorIncomeTaxProvider>());
```

Payroll uses the provider named in **Settings > Payroll** (`PayrollSettings.TaxProvider`); empty uses the only one, or the only one besides the built-in rules (`TaxTables`).

`IIncomeTaxProvider.GetElectionJurisdictionsAsync(date)` (a default interface member returning `null`) tells Payroll which jurisdictions' elections the provider reads on a day, so people are asked only for those. Return `null` when the engine can't tell (Payroll then asks for every jurisdiction a person is registered or works in). The built-in provider returns the jurisdictions of its enabled rules in effect that use elections or have an `ExemptionAllowance`, reading `ElectionsFrom` when a rule names one.

## Income tax rules

`IncomeTaxRule` (catalog entry, `IncomeTax` collection, **Commerce > Taxation > Income Tax Rules**). A rule applies when the payer is registered in the jurisdiction that collects it, it covers the income kind, the person is in its jurisdiction (for one below a country) and its residency, and in none of its excepted jurisdictions.

| Field | Use |
| --- | --- |
| `TaxCode`, `Name` | Such as `US-FIT`; versions of one code can't overlap |
| `Jurisdiction`, `CollectedBy` | A jurisdiction code at any level; another agency that collects it (`CA-ON` collected by `CA`) |
| `ByPlaceOfWork` | Match by where the person works (Canada's province of employment) |
| `ExceptJurisdictions` | People it doesn't apply to (`CA-QC` for CPP) |
| `Category`, `IncomeKinds`, `Payer` | Income taxed, kinds of income (empty is all), who pays |
| `Source`, `Method` | The kind of rule (fixed after creation) and its calculation or withholding method |
| `Rate`, `FixedAmount`, `TaxTableId` | The amount |
| `PayerValue` | The kind of value each payer has for the tax (`IncomeTaxPayerValueKinds`), read from the request's `PayerValues` by `TaxCode` (`IncomeTaxRulesProvider.PayerValueFor`). `Rate`: the payer's percent replaces `Rate` on a flat rate rule, `Rate` applying to a payer without one (with neither, the rule isn't worked out and the result warns). `Multiplier`: the payer's multiplier replaces `ShareMultiplier` on a share of another tax. `IncomeTaxRule.WithPayerValue(value)` returns the copy worked out. The obsolete `RateFromRegistration: true` reads as `Rate` |
| `Residency` | `IncomeTaxResidency`: `Any` (default), `Resident` (the jurisdiction is a home jurisdiction), `Nonresident` (a work jurisdiction and not a home one) |
| `ExclusiveGroup`, `GroupPriority` | Of the applicable rules of one group, only the lowest priority is worked out (a home city's resident rate before the work city's nonresident rate) |
| `ElectionsFrom` | The jurisdiction whose election the rule reads instead of its own (`US-MI` for `US-MI-DETROIT`) |
| `ExemptionAllowance` | Flat rate rules: each `Exemptions` claimed on the election lowers a year's income by this amount, never below zero |
| `DeductedTaxCodes` | A withholding method that deducts the employee's other taxes of the same pay (the state certificate method's Social Security and Medicare) |
| `WageBase`, `WageThreshold`, `YearlyExemption`, `YearlyMaximum` | Year limits |
| `ShareOfTaxCode`, `ShareMultiplier` | A share of another tax (1.4 times EI), or the payer's own multiplier with `PayerValue` `Multiplier` |
| `Tables`, `Parameters` | A withholding method's tables (by key) and numbers |
| `Annualize`, `UsesElections`, `AllowanceAmount` | Year tables; the person's election |
| `SupplementalRate`, `SupplementalExcessRate`, `SupplementalExcessThreshold` | Flat rates on supplemental income |
| `EffectiveFrom`, `EffectiveTo`, `Enabled` | Dated versions |
| `VerifiedBy`, `VerifiedUtc`, `VerificationSource` | Who checked the rule against the agency's publications (`IsVerified`); informational only |

Contributions and flat taxes are worked out first, then withholding methods that use them (`UsesOtherTaxes`), then shares. Each source owns its amount fields (`IncomeTaxRuleSources.FlatRateFields` and others); the handler clears the rest on save or import and validates what the source needs. A rule without a source gets one on load (`IncomeTaxRuleSources.Infer`).

**Add income tax rule** opens a dialog of sources (`IncomeTaxRuleSource_Link` shape, alternate `IncomeTaxRuleSource_Link__{Name}`). The editor shows the shared fields (`IncomeTaxRuleDisplayDriver`, including `Residency`, `ExclusiveGroup`, `GroupPriority` and `ElectionsFrom`) and the source's card (`IncomeTaxFlatRateDisplayDriver` with `ExemptionAllowance` and **Each payer has its own rate**, `IncomeTaxShareOfTaxDisplayDriver` with **Each payer has its own multiplier**, `IncomeTaxTableDisplayDriver`, `IncomeTaxFixedAmountDisplayDriver`, or `IncomeTaxWithholdingDisplayDriver` for a pack's method, with `DeductedTaxCodes` when the source lists it).

**Verifying rules.** The list shows a **Verified** or **Not verified** badge; **Verify** in a row's actions (`IncomeTaxRulesController.Verify`, optional `source`) marks the rule checked by the signed-in user now, with `VerifyIncomeTaxRules` (security critical, Administrator by default). Any edit clears the mark: `IncomeTaxRuleHandler` keeps it only when the values handed to the manager carry `VerifiedUtc` (the Verify action, or an import of a rule exported verified).

## Country packs

```csharp
// In a country pack's Startup.
services.AddIncomeTaxCategory("InsurableEarnings", LocalizationSource.Create<Startup>("Insurable earnings"));
services.AddElectionFieldSet(MyElectionFields.Create());
services.AddIncomeTaxWithholdingMethod<RuritaniaWithholdingMethod>();
services.AddIncomeTaxRuleSource(
    "RuritaniaWithholding",
    LocalizationSource.Create<Startup>("Ruritania income tax"),
    LocalizationSource.Create<Startup>("The tax agency's formula, with each person's withholding form."),
    method: "RuritaniaWithholding",
    position: 60);
```

`AddIncomeTaxRuleSource(name, displayName, description, method, position, fields, usesWithholdingEditor)`: a source with a withholding method needs no driver (`IncomeTaxWithholdingDisplayDriver` shows its tables and parameters). A pack needing other fields derives from `IncomeTaxRuleSourceDisplayDriver` (`CrestApps.OrchardCore.Taxation.Core.Drivers`), passes `usesWithholdingEditor: false` and lists its `fields:`.

An `ElectionFieldSet` has a `Jurisdiction` (`*`, a code, or a prefix such as `CA-*`), a `DisplayName` (`[JsonIgnore]`) and `Fields` of `ElectionField(Name, Label, Kind)` (`ElectionFieldKind`). The generic set (`*`) asks for `FilingStatus`, `Allowances`, `ExtraWithholding` and `Exempt`.

```csharp
using System.Text.Json.Serialization;
using CrestApps.OrchardCore.Taxation.Services;
using OrchardCore.Localization;

public sealed class RuritaniaWithholdingMethod : IIncomeTaxWithholdingMethod
{
    private static readonly LocalizationSource _displayName = LocalizationSource.Create<RuritaniaWithholdingMethod>("Ruritania withholding");

    public string Name => "RuritaniaWithholding";

    [JsonIgnore]
    public LocalizationSource DisplayName => _displayName;

    public IReadOnlyList<IncomeTaxWithholdingInput> Tables { get; } =
    [
        new("Brackets", LocalizationSource.Create<RuritaniaWithholdingMethod>("Yearly brackets")),
    ];

    public IReadOnlyList<IncomeTaxWithholdingInput> Parameters { get; } =
    [
        new("PersonalAmount", LocalizationSource.Create<RuritaniaWithholdingMethod>("Personal amount")),
    ];

    public async Task<decimal> CalculateAsync(IncomeTaxWithholdingContext context, CancellationToken cancellationToken = default)
    {
        var yearly = context.Income * context.PeriodsPerYear - context.Parameter("PersonalAmount");

        if (yearly <= 0)
        {
            return 0m;
        }

        var yearTax = await context.ComputeTableAsync("Brackets", yearly, cancellationToken);

        return Math.Round(yearTax / context.PeriodsPerYear + context.Amount("ExtraWithholding"), 2, MidpointRounding.AwayFromZero);
    }
}
```

`IncomeTaxWithholdingContext` gives `Rule`, `Request`, `Election`, `Income`, `SupplementalIncome` (when `HandlesSupplementalIncome`), `PeriodsPerYear`, `OtherTaxes` (when `UsesOtherTaxes`), `ComputeTableAsync`, `LowestRateAsync`, `RateAtAsync`, and helpers `Value`, `Amount`, `Parameter`, `OtherTax`, `PersonIn`.

## Shipped packs

| Feature | Election forms | Methods | Recipe |
| --- | --- | --- | --- |
| United States Income Tax | Form W-4 (`US`, with **Nonresident alien**), state withholding certificate (`US-*`) | `UnitedStatesFormW4` (Publication 15-T, Worksheet 1A), `UnitedStatesStateCertificate` (a state's annualized method) | `IncomeTaxUnitedStatesFederal2026`: `US-FIT`, `US-SS-EE`, `US-SS-ER`, `US-MED-EE`, `US-MED-ER`, `US-MED-ADD`, `US-FUTA`, `US-BWH` |
| Canada Income Tax | TD1 (`CA`), provincial TD1 (`CA-*`), TP-1015.3 (`CA-QC`) | `CanadaFederal`, `CanadaProvincial` (CRA T4127 Option 1 with the bonus method), `QuebecTP1015` | `IncomeTaxCanada2026`: every province and territory with the July 1, 2026 changes, CPP, CPP2, EI (employer 1.4 times, or the employer's own reduced multiplier: `CA-EI-ER` and `CA-EI-QC-ER` take a `Multiplier`), QPP, QPP2, QPIP, and the Quebec health services fund (`CA-QC-HSF`, the employer's own `Rate`, 1.65% when it has none) |

For a Form W-4 from 2020 or later marked **Nonresident alien**, the rule's `NonresidentAlienAddition` parameter (16,100 in the 2026 recipe) is added to the year's wages before withholding.

## United States: state and local taxes

No state or city figures ship: a state is data, a rule per state and year. Add them as rules (a `FlatRate` state unemployment rule with `PayerValue` `Rate`, each employer's rate kept by its tax code, a `TaxTable` state income tax, the rules below) or use a tax engine's provider.

**State income tax (withholding certificate)** (source and method `UnitedStatesStateCertificate`) is for a state that withholds by its guide's annualized method (Michigan, Massachusetts, Virginia and others). It annualizes the period's wages, withholds nothing at or under `NoTaxThreshold`, takes off the deductions and exemptions and the employee's taxes named in `DeductedTaxCodes` (up to `DeductedTaxesLimit` a year), works out the `Brackets` table progressively (rates as fractions), and divides by the periods. It runs after the contributions, and a state rule keeps `UsesElections` on.

| Key (`UnitedStatesStateCertificateParameters`) | Kind | Use |
| --- | --- | --- |
| `Brackets` | table (required) | A year's taxable wages |
| `NoTaxThreshold` | parameter | Year's wages at or under which nothing is withheld (Massachusetts 8,000) |
| `StandardDeduction` | parameter | Everyone's deduction (Virginia 8,750) |
| `HeadOfHouseholdDeduction` | parameter | Added for a head of household (Massachusetts 2,400) |
| `FirstExemption`, `AdditionalExemption` | parameters | The first exemption claimed and each further one |
| `SpecialExemption` | parameter | Each exemption for age or blindness |
| `DeductedTaxesLimit` | parameter | Most of the `DeductedTaxCodes` taxes taken off a year; none given means all |

The person's state certificate is the election field set of every US jurisdiction below the country (`US-*`, `UnitedStatesStateCertificateFields`): `Exemptions`, `SpecialExemptions`, `HeadOfHousehold`, `Allowances`, `ExtraWithholding`, `Exempt`.

A city tax is a flat rate rule of the city's jurisdiction. Michigan's cities are two rules per city in one exclusive group, each reading the state certificate's exemptions:

```json
{
  "steps": [
    {
      "name": "IncomeTaxRules",
      "Rules": [
        {
          "TaxCode": "US-MI-DETROIT-R", "Name": "Detroit income tax", "Jurisdiction": "US-MI-DETROIT",
          "Category": "IncomeTax", "Payer": "Employee", "EffectiveFrom": "2026-01-01", "Enabled": true,
          "Source": "FlatRate", "Rate": 2.4, "Residency": "Resident",
          "ExclusiveGroup": "US-MI-CITY", "GroupPriority": 0, "ElectionsFrom": "US-MI", "ExemptionAllowance": 600
        },
        {
          "TaxCode": "US-MI-DETROIT-NR", "Name": "Detroit income tax (nonresident)", "Jurisdiction": "US-MI-DETROIT",
          "Category": "IncomeTax", "Payer": "Employee", "EffectiveFrom": "2026-01-01", "Enabled": true,
          "Source": "FlatRate", "Rate": 1.2, "Residency": "Nonresident",
          "ExclusiveGroup": "US-MI-CITY", "GroupPriority": 1, "ElectionsFrom": "US-MI", "ExemptionAllowance": 600
        }
      ]
    }
  ]
}
```

A resident of a taxing city pays only its resident rate; anyone else working in a taxing city pays its nonresident rate. The payer must be registered in the city's jurisdiction (or the rule names `CollectedBy`). A contribution such as Massachusetts' paid family and medical leave is a `FlatRate` rule of category `SocialInsurance` with its wage base. Payroll gives the home jurisdictions from the home address and the work jurisdictions from the work site team or the employer, and prints state and local wages and tax in W-2 boxes 15 to 20 (see `orchardcore-payroll`).
