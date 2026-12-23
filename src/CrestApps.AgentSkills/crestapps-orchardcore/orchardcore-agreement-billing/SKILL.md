---
name: orchardcore-agreement-billing
description: Skill for the CrestApps Orchard Core Agreement Billing module (CrestApps.OrchardCore.Agreements.Invoicing), which bills agreements through Invoicing. Covers recurring lines on recurring plans, overage of closed periods, milestones and top-ups, each charged once, AgreementBillingTerms with CollectionMode Manual or AutoPay and BillFrom, the Billing card with Bill now and Bill again, credits for suspended or canceled days, AgreementBillingSettings, IAgreementBillingService, IAgreementBillingForecaster, IAgreementBillingObserver, the hourly Agreement billing task and the Agreement Overdue, Payments Current and Payment Setup events with the Check Agreement Payments task. Use this skill when requests mention invoicing a contract or retainer every month, charging an agreement automatically, billing overage hours or milestones, or suspending unpaid agreements. Strong matches include AgreementBillingRecord, AgreementCollectionMode, PaymentSetupMissing and ManageAgreementBillingSettings.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Agreement Billing

## Bill Agreements Through Invoicing, Each Charge Once

You are an Orchard Core expert. Generate accurate setup, recipes and code for the CrestApps Agreement Billing module. Agreements (`orchardcore-agreements`) keeps the lines, entitlements and periods; this module turns them into invoices (`orchardcore-invoicing`), collected by hand or charged to the account's saved payment method.

### Guidelines

- Install `CrestApps.OrchardCore.Agreements.Invoicing` in the web/startup project. Reference `CrestApps.OrchardCore.Agreements.Invoicing.Abstractions` from your module.
- Charging automatically also needs Checkout with a provider that charges saved payment methods (Stripe, or Pay by Bank Account). Without it invoices are issued and stay unpaid.
- This module is the only one that bills an agreement's overage. A feature that bills time without a billable source must leave covered time out itself (`IBillableCoverage`).
- To work out what an agreement will come to, ask `IAgreementBillingForecaster`; never compute it a second time.
- Give an agreement a `Currency`: one with prices and no currency isn't billed.
- Observers are told at least once: do nothing the second time.
- All recipe JSON must be wrapped in `{ "steps": [...] }`. All C# classes must use the `sealed` modifier, except View Models.

### Feature

| Feature | ID | Depends on |
|---|---|---|
| Agreement Billing (category Commerce) | `CrestApps.OrchardCore.Agreements.Invoicing` | Agreements, Invoicing, Invoicing Recurring |

Turning it on also shows top-up prices and milestones in the agreement editors. Money entitlements stay hidden: nothing counts what is billed against them yet.

## Settings, Menu and Permissions

**Settings > Agreements > Billing** (group `agreement-billing`, permission `ManageAgreementBillingSettings`, Manage the agreement billing settings).

| `AgreementBillingSettings` | Meaning |
|---|---|
| `DefaultCollectionMode` | `Manual` (default) or `AutoPay` for new agreements |
| `PaymentTermId` | The payment term of these invoices |
| `SendInvoices` | **Send invoices collected by hand** by e-mail when issued |
| `CreditUnusedDays` | **Credit unused days** on a draft credit note (`true` by default); off, they are waived |

The **Billing** card of an agreement (**Content > Agreements**) shows how it is collected and from when, the next and last invoices, what isn't billed and why, and **Bill now** (`Admin/agreements/bill/{id}`) and **Bill again** for a void invoice. Seeing it needs **View invoices**; billing, and changing how or from when it is collected, needs **Manage agreements with accounts** and **Issue invoices**.

## Recipe and Deployment

The settings travel in the `Settings` step (deployment step **Agreement billing settings**). How one agreement is collected travels in its `Properties`. Billing records don't travel: on another site set `BillFrom` to the first day that site bills.

```json
{
  "steps": [
    { "name": "Feature", "enable": [ "CrestApps.OrchardCore.Agreements.Invoicing" ], "disable": [] },
    {
      "name": "Settings",
      "AgreementBillingSettings": {
        "DefaultCollectionMode": "AutoPay",
        "SendInvoices": false,
        "CreditUnusedDays": true
      }
    },
    {
      "name": "Agreements",
      "Agreements": [
        {
          "Name": "Managed services",
          "AccountId": "4d33nzx1h8tcms96qw9qsjn9xj",
          "StartDate": "2027-01-01",
          "Currency": "USD",
          "Additions": [
            { "Description": "Managed services", "Quantity": 1, "UnitPrice": 800, "Frequency": "Month", "Timing": "Advance", "ProRata": "Daily" }
          ],
          "Properties": {
            "AgreementBillingTerms": { "CollectionMode": "Manual", "BillFrom": "2027-02-01" }
          }
        }
      ]
    }
  ]
}
```

## What Is Billed, and When

| Charge | Billed |
|---|---|
| A period of a recurring line | In advance on its first day, in arrears on its last |
| Overage of a closed period of an Hours entitlement | When the period closes (three days after it ends), at the rate in effect on its first day; a rate of 0 is free, no rate is listed under **Not billed** |
| Work logged after the last period of an ended agreement | On a line of its own, for up to 90 days |
| A milestone | On its due day, or when it is marked billable |
| A top-up with a price | When it is bought; refused on `AutoPay` when the account has no payment method |

- Each agreement has an `AgreementBillingRecord` with one charge per billed thing, saved in one transaction with its draft invoice, so nothing is billed twice whatever repeats.
- `ProRata` `Daily` bills a part of a period by its days; `None` bills the period whole.
- The recurring plans under **Commerce > Recurring invoices** are only the schedule; those pages offer no edit, pause or cancel for them.
- Taxes are the line's own (`TaxCategoryCode`, `TaxTreatment`) or follow its product.
- `BillFrom` is the first day billed. Left empty, it is the start, when the agreement started at most 31 days before its billing starts, else today. What was due before it is listed and not billed. It can't change once something is billed, nor can the currency.
- The **Agreement billing** background task runs hourly (at minute 25).

## Collection

| Mode | Invoices |
|---|---|
| `Manual` | Issued, sent when the settings say so, never charged |
| `AutoPay` | Issued and charged to the account's default payment method when due |

- Only the account's own payment methods are charged; its billing admin keeps them on the account's payment methods page (`orchardcore-checkout`).
- An agreement that gets another account goes to `Manual` until someone with **Issue invoices** chooses **Automatically** again.
- A change that charges days before today on an `AutoPay` agreement needs **Issue invoices**, whoever makes it. A workflow or recipe that runs with nobody signed in acts for the site.
- Reminders paused on the invoice, its transaction or the customer hold the charge; a scheduled charge is asked again right before it is made (`ITransactionChargeHold`).
- An invoice that was settled and is owed again, such as after a returned payment, is never charged by itself again.

| Change | Billing |
|---|---|
| Suspended | Nothing is billed; billed days off are credited once it resumes or is canceled |
| Canceled or ended | What was due, and the last period's overage, are still billed |
| Amended | Each day at the terms in effect that day: a charge for more, a draft credit for less |
| Renewed | The renewal has plans of its own and is collected as before |
| Invoice voided | Not billed again until **Bill again** |
| Draft invoice deleted | Billed again on the next run |

## Use It From Code

```csharp
agreement.Put(new AgreementBillingTerms { CollectionMode = AgreementCollectionMode.AutoPay });
await agreementManager.CreateAsync(agreement);
await session.SaveChangesAsync();
await lifecycleService.ApplyAsync(agreement.ItemId, AgreementAction.Activate);

// Billing starts with the activation. This makes sure of it and says what was billed, or why nothing was.
var result = await agreementBillingService.StartAsync(agreement.ItemId);
```

| Contract | Members |
|---|---|
| `IAgreementBillingService` | `StartAsync(agreementId, start)`, `SyncAsync(agreementId)`, `BillAgainAsync(agreementId, invoiceId)`, `SyncDueAsync()`, `FindAsync(agreementId)` |
| `IAgreementBillingForecaster` | `ForecastAsync(agreement, until)`: each charge until a day, without tax, the tax and together; saves nothing, and `Problems` says what can't be billed |
| `IAgreementBillingObserver` | `OnPaymentSetupMissingAsync`, `OnPaymentSetupCompletedAsync`, `OnOverdueAsync`, `OnPaymentsCurrentAsync` |

```csharp
public sealed class OverdueAgreementNotifier : IAgreementBillingObserver
{
    private readonly IAccountManagerMessenger _messenger;

    public OverdueAgreementNotifier(IAccountManagerMessenger messenger)
    {
        _messenger = messenger;
    }

    public Task OnOverdueAsync(Agreement agreement, AgreementBillingRecord billing, string invoiceId, CancellationToken cancellationToken = default)
        => _messenger.TellOnceAsync(agreement.AccountId, invoiceId, cancellationToken);
}

// Startup: services.TryAddEnumerable(ServiceDescriptor.Scoped<IAgreementBillingObserver, OverdueAgreementNotifier>());
```

`IAccountManagerMessenger` stands for your own service.

## Workflows

| Activity (category Agreements) | Notes |
|---|---|
| **Agreement Payment Setup Missing**, **Agreement Payment Setup Completed** | An `AutoPay` agreement whose account has no default payment method, and when one was added |
| **Agreement Overdue** | Input adds `InvoiceId`. An invoice with a payment on its way doesn't fall overdue |
| **Agreement Payments Current** | Nothing is overdue any more; `IsPaid` is `false` when that wasn't by money |
| **Check Agreement Payments** (`CheckAgreementPaymentsTask`) | `AgreementId`, `Check` (`Overdue` or `PaymentMethod`), `AllOfAccount`. Outcomes `Overdue`, `OnItsWay`, `Suspended`, `Clear`, `Failed`, or `Missing`, `Clear`, `Failed`. Reads only |

Example workflows and the whole setup are in the contract to cash reference: [contract-to-cash.md](../orchardcore-proposals/references/contract-to-cash.md).

## Troubleshooting

| Symptom | Check |
|---|---|
| Nothing is billed | Not active, no `Currency`, a quantity source that can't be read, or everything due lies before `BillFrom`. The card says which. |
| Overage isn't billed | No overage rate, or the rate took effect after the period's first day. Amend with an earlier effective date. |
| **No payment method to charge** | The account's billing admin must add one; open invoices are then charged within the hour or with **Bill now**. |
| The unpaid invoice isn't charged | Reminders are paused, days on it are to be credited, or it bills another account. |
| Hours are missing from other invoices | They belong to the agreement; see **Not billed** and **Waiting for the renewal** on its card. |
| The mode is read-only | The user lacks **Issue invoices**. |

Related skills: `orchardcore-agreements`, `orchardcore-invoicing`, `orchardcore-transactions`, `orchardcore-checkout`, `orchardcore-proposals`, `orchardcore-bank-debits`.
