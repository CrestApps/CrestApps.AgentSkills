# Filings, garnishments, My Pay and AI tools

## Liabilities and deposits

`ITaxLiabilityService` derives liabilities (never stored) from the tax lines of final statements, both sides, by the jurisdiction they are remitted to (`PayStatementLine.RemittedTo`, else their own) and group (`TaxLiabilityGroups.Withholding`, `Unemployment`, `NonPayrollWithholding`), into periods of the registration's `DepositFrequency` (`DepositSchedules`: `Monthly`, `SemiWeekly`, `Quarterly`, `QuarterlyMidMonth`, `TwiceMonthly`, `FourTimesMonthly`, `Annual`; US unemployment always by quarter). The business records what it paid as `TaxDeposit`s (`ITaxDepositManager`, the **Liabilities** page or the `PayrollTaxDeposits` step). Due dates are not moved off weekends or holidays (except the working days of `FourTimesMonthly`).

## Filings

A filing is prepared from a Taxation **tax form** whose source is **Payroll** (`PayrollConstants.TaxFormSource`): `IPayrollFilingService.FormsForAsync` lists the enabled forms of the jurisdictions an employer is registered in. `IPayrollFilingService` prepares a `PayrollFiling` as a draft (prepare again on request) over the period's final statements, pay codes, profiles and deposits, marks it filed with the day and confirmation (then immutable; people get `TaxFormReady`), and amends it with a new draft naming it (`AmendsId`). A filed form and the deposits counted in it are kept.

| Feature | Forms (tax form `Name`) |
|---|---|
| United States Payroll Filings | `US-941`, `US-940` (reads the `US-FUTA` rule), `US-945` (backup withholding), `US-W2` (W-2 and W-3; boxes 8, 10, 11 and 12 from pay codes that report to `W2:12D` and the like; boxes 15 to 20 per state and locality), `US-1099NEC` (1099-NEC and 1096, the form's `ReportingThreshold` yearly value: 2,000 from 2026, 600 before) |
| Canada Payroll Filings | `CA-T4` (T4 slips and T4 Summary, box 10 province of employment, box 45 dental benefits from the employer's **Canada** card; the form's `MaximumInsurableEarnings` and `MaximumPensionableEarnings` yearly values), `CA-RL1` (RL-1 slips and Summary) |

### Payroll's tax forms

The forms are records under **Commerce > Taxation > Tax forms** (`ManageTaxForms`), built from fields with formulas, yearly values and checks (see `orchardcore-tax-filing`). They ship as the recipes **United States Payroll: federal tax forms** (`PayrollUnitedStatesTaxForms`) and **Canada Payroll: T4 and RL-1 tax forms** (`PayrollCanadaTaxForms`); turning on a country feature, or updating a site that had it on, adds the forms the site doesn't have yet (Taxation's `TaxFormRecipeSeeder`). Edit a form to follow a new year's layout instead of waiting for code.

- **Functions** (`PayrollTaxFormFunctions`): `WAGES(category)`, `TAX(code, ...)`, `TAXABLE(code, ...)`, `HASTAX(code, ...)` (codes take `*`), `PAYKIND(kind)`, `PAYCODEFIELD(name)`, `GROSS()`, `HEADCOUNT(day)`, `DEPOSITS(jurisdiction, [group])`, `RULE(code, figure)`, `ACCOUNT(jurisdiction)`, `REGIONWAGES()`, `REGIONTAX()`, `LOCALWAGES()`, `LOCALTAX()`, and with Canada Payroll Filings `DENTALCODE()` (`CanadaTaxFormFunctions`).
- **Recipients**: each reported person (grouped by pay profile), or each person and province for a form with a statement per jurisdiction. A field with **Pay codes report to it** adds the lines of the pay codes whose `FormBoxes` name it (`PayCodeFieldPrefix` plus the field's number, such as `W2:12D`).
- **The Payroll card** of the form editor (`PayrollTaxFormSettings` in the form's `Properties`): `Workers` (`PayrollTaxFormWorkers`, such as `Contractors`), `PeopleJurisdiction`, `ListJurisdictionAmounts` (a W-2's boxes 15 to 20, kept on `PayrollFilingPerson.JurisdictionAmounts`) and `PayCodeFieldPrefix`.
- `PayrollTaxFormFiling` wraps each enabled form as an `IPayrollFilingForm`; `PayrollTaxStatementDocument` prints a person's statement from the form's statement settings; `PayrollTaxFormUsage` keeps a form with filings from being deleted (turn it off instead). A module can still add a form in code with `services.AddPayrollFilingForm<T>()`; a tax form of the same name takes its place.

```json
{
  "steps": [
    {
      "name": "TaxForms",
      "Forms": [
        {
          "Name": "US-945",
          "DisplayName": "Form 945 (annual return of withheld federal income tax)",
          "Source": "Payroll",
          "Jurisdiction": "US",
          "Period": "Year",
          "Properties": { "PayrollTaxFormSettings": { "Workers": "Contractors" } },
          "Fields": [
            { "Number": "2", "Label": "2 Backup withholding", "Level": "Filing", "Formula": "TAX('US-BWH')" },
            { "Number": "4", "Label": "4 Total deposits for the year", "Level": "Filing", "Formula": "DEPOSITS('US', 'NonPayrollWithholding')" },
            { "Number": "5", "Label": "5 Balance due", "Level": "Filing", "Formula": "GREATEST(0, [2] - [4])" }
          ]
        }
      ]
    }
  ]
}
```

### W-2 state and local boxes

Boxes 15 to 20 come from the employee's income tax lines of each jurisdiction below the country (the form's **List the income taxes below the country**, `PayrollFilingSums.JurisdictionAmounts`): the state and the employer's state id from its registration there (the one for `IncomeTax` first), state wages and income tax, and for each local jurisdiction its wages, tax and locality name (the code after the region, `DETROIT` for `US-MI-DETROIT`). They print as rows on the W-2 PDF; the W-3 adds them up in boxes 16 to 19 with `REGIONWAGES()` and the like. A state or local tax with nothing withheld (an exempt person) has no line, so its wages aren't on the W-2. The EFW2 file writes no RS state records yet.

- **SSA EFW2**: the **W-2 wage records** data set and the `efw2` file format write RA, RE, RW, RT and RF records for one employer and year. The full SSN is read only for `ViewTaxIds`, each read recorded, and travels encrypted (`ProtectedSsn`) so only the EFW2 format reads it. The submitter id is the account id of an employer registration whose agency is `SSA`. A row without an SSN, or a box the file can't write, refuses the file.
- **CRA T4 XML**: the **T4 slips** data set and the `t4xml` format (`Submission`, `T619`, `Return`, `T4Slip`, `T4Summary`). A slip without a valid SIN or province of employment, or an employer without an RP account, contact or dental code, refuses the file. Not validated against the CRA XSD.
- Canada: an employee of an employer registered in `CA` needs exactly one province of employment from the work site team's **Payroll** card jurisdictions (a pay profile blocker). A SIN must pass the mod-10 check. Not yet supported: Record of Employment, Canadian direct deposit (pay by check), commission methods, Quebec's other employer contributions.
- State and local taxes are income tax rules: a state that withholds by its annualized method uses the **State income tax (withholding certificate)** rule (`UnitedStatesStateCertificate`) with each person's state certificate (`US-*` election); a city tax is a flat rate rule with `Residency`, an `ExclusiveGroup` and the state certificate's exemptions (see `orchardcore-taxation`); or they come from a tax engine.

## Year end

`YearEndBlockersAsync`, `CloseYearAsync`, `ReopenYearAsync`: a year closes once every run with a pay date in it is paid or cancelled. Closing prepares the per-person forms and adds the year to `Employer.ClosedYears`; no run of a closed year is opened, calculated or processed, and no statement voided.

Pages: **Payroll > Liabilities and filings > Liabilities**, **Filings** (**Prepare**, **Mark as filed**, **Prepare again**, **Amend**, people's PDFs) and **Year end**, each for `ManagePayrollFilings` per employer. With Multiple Employers on, each page has an employer filter.

## Garnishments

`GarnishmentOrder` (`IGarnishmentOrderManager`, Payroll collection): pay profile, `Type`, case number, agency, deduction pay code, `Amount` and/or `Percent` of disposable earnings, `LimitPercent`, `ProtectedWeeklyAmount`, `ExemptAmount`, `TotalOwed`, `Withheld`, `Priority`, received, start and end dates, `Status`, payee (name, address, `PaymentMethod` `Check`, `BankAccount` or `Outside`).

- `GarnishmentDefaults` gives each type its US federal limit and priority: support 50% (60, or 50 with `OtherDependents`, plus 5 for `ArrearsOver12Weeks`, at most 65), student loan 15%, creditor 25% with 30 times the federal minimum wage a week protected; support first, then tax levies, bankruptcy, student loans, creditors. A federal levy needs `ExemptAmount`.
- The step (order 750) adds one line per order (`PayStatementLine.GarnishmentOrderId`), with a warning when a limit held it back.
- When a statement is issued, `GarnishmentStatementObserver` moves `Withheld` (lock `Payroll:Garnishment:{order}`) and sends the money to the payee from the employer's funding account by check or ACH (source kind `PayrollGarnishment`, idempotency key `payroll-garnishment:{statement}:{order}`). A failed remittance is retried with **Send again**. A void stops the payment and gives the withholding back.
- **Payroll > Garnishments** (`ManageGarnishments` per employer). An order that withheld anything is released, never deleted. Nobody manages their own order unless `AllowChangingOwnPay`.
- Data set **Garnishments** (`ExportPayrollData`; case number and court only for `ManageGarnishments` of the employer).

## My Pay

My Pay (`CrestApps.OrchardCore.Payroll.SelfService`) shows a person their own pay in the **Pay** section of their own staff profile, linked from **Staff > My profile** (`ViewOwnPay`); `~/Admin/my-pay` redirects there. `MyPayController` reads only the records of the staff member linked to the signed-in user; drafts and other people's records are not found.

- Statements (not drafts), stubs (PDF, `PayStubService`), filed tax forms (W-2, 1099-NEC, T4, RL-1), pay profiles and a link to Banking's **My bank accounts**.
- **Pay details** (`ManageOwnPayDetails`): the profile editor in the `MyPay` group, limited to tax elections and the net pay split. A save notifies `PayDetailsChanged` to the person.
- With `PayrollSettings.EmployeeReview`, a calculation sends **Review your coming pay** (`PayReviewRequested`); the person answers at `my-pay/review/{id}` with **This looks right** or **Ask about it**, which notifies the preparer (`PayReviewQuestioned`). Nothing is blocked.
- The person's own pay always asks for the password each time their profile opens (`StaffPayPrivacy`).

## Payroll AI Tools

`CrestApps.OrchardCore.Payroll.AI` (off by default; pay goes to the site's AI provider when a profile uses a tool) registers two tools with `AddCoreAITool` when the AI Agent feature is on, each with the rule that says who may call it, in the **Payroll** category of an AI profile's tools. Both run as the signed-in person and never return a tax id or account number.

| Tool name | Mirrors | Answers |
|---|---|---|
| `payrollMyPayStatement` | My Pay, `ViewOwnPay` | The person's latest (or numbered) final statement: lines, gross, net, how net was paid, balances, change since the previous statement |
| `payrollPayRunChanges` | The pay run page, `ViewPayRuns` for its employer | A run against the latest paid run of the same employer and schedule: totals, joiners and leavers, the 25 biggest net changes |

See `orchardcore-ai-tools` to add the tools to an AI profile.
