---
name: orchardcore-payment-authorizations
description: Skill for the CrestApps Orchard Core Payment Authorizations module (CrestApps.OrchardCore.PaymentAuthorizations), a payer's signed permission to charge a saved bank account or card. Covers IPaymentAuthorizationService (RequestAsync, ReserveAsync, ReleaseAsync, RevokeAsync, GetActiveForAsync), PaymentAuthorizationScope with amount, frequency and record limits, the BankDebit and Card rails and AddPaymentAuthorizationRail, IPaymentAuthorizationObserver, versioned texts with merge fields, the payer's pages, Content > Payment authorizations, retention, the PaymentAuthorizationSettings recipe and deployment step, notifications and workflow events. Use this skill when requests mention ACH or card authorization forms, a mandate, permission for recurring charges, charge limits or revoking an authorization. Strong matches include PaymentAuthorization, PaymentAuthorizationCreate, PaymentAuthorizationQuery, MethodReference, StandardEntryClass and ManageOwnPaymentAuthorizations.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Payment Authorizations

## Signed Permission to Charge

You are an Orchard Core expert. Generate accurate setup and code for the CrestApps Payment Authorizations module. It keeps what a payer allowed: which saved method, for what, the most one payment may take, how often and until when. A module that charges asks it before every charge. It charges nothing itself and never holds an account or card number.

### Guidelines

- Install `CrestApps.OrchardCore.PaymentAuthorizations` in the web/startup project. Reference `CrestApps.OrchardCore.PaymentAuthorizations.Abstractions` from your module.
- Set up an e-mail provider: signers get their copy by e-mail. Without one, copies wait in the outbox and are given up after about 17 hours.
- Call `ReserveAsync` right before each charge. `GetActiveForAsync` is only for showing whether a charge would be allowed.
- Check the user's permission before you call the service: it trusts its caller.
- `RequestAsync`, `ReserveAsync`, `ReleaseAsync`, `RevokeAsync` and `RecordLinkShownAsync` save your session. Make your own changes first and read your records again afterwards.
- Never pass an account or card number. `MethodReference` is the `ItemId` of the saved method Checkout keeps, or the provider's id of one it doesn't keep.
- The built-in texts are drafts. Tell the user to have the texts and the retention time reviewed by an attorney.
- All recipe JSON must be wrapped in `{ "steps": [...] }`. All C# classes must use the `sealed` modifier, except View Models.

### Feature

| Feature | ID | Depends on |
|---|---|---|
| Payment Authorizations (category Organization) | `CrestApps.OrchardCore.PaymentAuthorizations` | Signatures, the templated e-mail outbox, `OrchardCore.Email`, CrestApps Resources, CrestApps Users |

**Bank Debits** depends on it (see `orchardcore-bank-debits`) and prepares the authorization from the payer's own bank account page.

## Pages and Permissions

| Page | Address | Permission |
|---|---|---|
| **Content > Payment authorizations** | `/Admin/payment-authorizations` | `ViewPaymentAuthorizations` |
| **Request authorization** | `/Admin/payment-authorizations/request` (`?payer=Kind:Id` fills in the payer) | `ManagePaymentAuthorizations` |
| One authorization (**Revoke**, **Withdraw**, **Send a new link**) | `/Admin/payment-authorizations/{id}` | `ViewPaymentAuthorizations`; `ManagePaymentAuthorizations` for the actions |
| **Settings > Payment authorizations** (group `payment-authorizations`) | `/Admin/Settings/payment-authorizations` | `ManagePaymentAuthorizations` |
| The payer's list and page (**Review and sign**, **Revoke**, **Download signed copy**) | `/payment-authorizations`, `/payment-authorizations/{id}` | `ManageOwnPaymentAuthorizations`, for a party whose billing the user manages |

| Permission | Label |
|---|---|
| `ManagePaymentAuthorizations` | Manage payment authorizations |
| `ViewPaymentAuthorizations` | View payment authorizations and their evidence (implied by the one above) |
| `ManageOwnPaymentAuthorizations` | Grant and revoke own payment authorizations |

Administrator gets all three by default, Authenticated the last one.

## Recipe and Deployment

The `PaymentAuthorizationSettings` step sets the texts and settings; the **Payment authorization settings** deployment step exports them. Authorizations are evidence and never move.

```json
{
  "steps": [
    { "name": "Feature", "enable": [ "CrestApps.OrchardCore.PaymentAuthorizations" ], "disable": [] },
    {
      "name": "PaymentAuthorizationSettings",
      "RetentionYears": 2,
      "CompanyName": "Contoso Services",
      "RevocationInstructions": "Write to us three business days before the next payment.",
      "Templates": [
        {
          "Rail": "BankDebit",
          "Text": "{{ Payer.Name }} authorizes {{ Company.Name }} to debit {{ Method.Label }} ending in {{ Method.Last4 }}. {{ RevocationInstructions }}"
        }
      ]
    }
  ]
}
```

- `RetentionYears` is 1 to 50 (2 by default). What the step leaves out stays; an empty value goes back to the built-in one. A text that differs becomes a new version, and a repeated run changes nothing.
- A text is Liquid written as plain text with `Payer.Name`, `Signer.Name`, `Company.Name`, `Method.Label`, `Method.Last4`, `MaxAmount`, `Currency`, `Frequency`, `Covers`, `Description`, `StartDate`, `EndDate`, `IsBusiness`, `StandardEntryClass` and `RevocationInstructions`.
- The site adds **What this authorization allows** at the end of every text, written from the rules charges are checked with. A text can't change it.

## Ask for an Authorization

```csharp
var result = await paymentAuthorizationService.RequestAsync(new PaymentAuthorizationCreate
{
    Payer = new PartyRef("Account", accountId),
    Rail = PaymentAuthorizationsConstants.Rails.BankDebit,
    MethodReference = savedMethod.ItemId,
    MethodLabel = "Contoso Bank checking",
    Last4 = "6789",
    HolderType = BankAccountHolderType.Business,
    Scope = new PaymentAuthorizationScope
    {
        SourceScope = PaymentAuthorizationSourceScope.Record,
        Source = new RecordRef("Agreement", agreementId),
        SourceDescription = "Invoices for your support plan",
        MaxAmount = 500m,
        Currency = "USD",
        Frequency = PaymentAuthorizationFrequency.Monthly,
    },
    SignerName = "Pat Payer",
    SignerEmail = "pat@example.com",
    SendEmail = true,
}, cancellationToken);
```

- `SourceScope`: `Record` (one record), `Kind` (every record of `SourceKind`) or `Any`.
- `Frequency`: `Once`, `Weekly`, `EveryTwoWeeks`, `Monthly`, `Quarterly`, `Yearly` or `AsNeeded` (no limit on the number). `MaxChargesPerPeriod` is 1 by default. Periods follow the calendar in the site's time zone.
- `StartDate` and `EndDate` limit the days. `Initialize` keeps facts of your rail (`authorization.Put(...)`).
- Before you show `result.SignUrl` to anyone but the signer, call `RecordLinkShownAsync(authorizationId, userId)`.
- Something that looks like an account or card number is refused in the reference, the method name, the signer's name and the description, and masked to its last four digits in the payer's name, titles and reasons.

## Check and Count Each Charge

```csharp
var reservation = await paymentAuthorizationService.ReserveAsync(new PaymentAuthorizationQuery
{
    Payer = payer,
    Rail = PaymentAuthorizationsConstants.Rails.BankDebit,
    MethodReference = savedMethod.ItemId,
    Amount = amount,
    Currency = "USD",
    Sources = [new RecordRef("Invoice", invoiceId), new RecordRef("Agreement", agreementId)],
}, chargeKey: $"invoice:{invoiceId}:1", cancellationToken);

if (!reservation.Succeeded)
{
    // Don't charge. IsBusy: try again in a moment. IsLimitReached: this period has no charge left.
}
```

- Payer, rail, method and currency must match, the amount must fit, one source must be covered, and the day and period must allow it.
- The same key (128 characters at most) counts once in a period, so a retry is safe.
- `ReleaseAsync(authorizationId, chargeKey)` gives back a charge that was certainly never sent. One that was refused, returned or refunded still counts.
- On several servers enable **Redis Lock**.
- With a payment method Checkout keeps, also check yourself that the payer is the party you bill, that `IPaymentMethodOwnerResolver.GetOwnersAsync(payer)` includes the method's owner, and that its last four digits match `Last4`.

| Status | Meaning |
|---|---|
| `Pending` | **Waiting to be signed**: allows nothing |
| `Active` | Signed and not past its last day |
| `Revoked`, `Expired` | Taken back, or past its last day |
| `Cancelled` | **Not granted**: declined, withdrawn, or unsigned 30 days after its link expired |

## Extend It

| Seam | Register with | Use it to |
|---|---|---|
| `IPaymentAuthorizationObserver` (`GrantedAsync`, `RevokedAsync`, `ExpiredAsync`) | `AddPaymentAuthorizationObserver<T>()` | React to changes. Throw to be told again (about a week); be idempotent. Never rely on it to stop charging |
| A rail | `AddPaymentAuthorizationRail(name, displayName, defaultText, defaultTextVersion)` | Add a payment method kind with its own text and version |

```csharp
services.AddPaymentAuthorizationRail(
    "SepaDebit",
    LocalizationSource.Create<Startup>("SEPA direct debit"),
    defaultText: "{{ Payer.Name }} authorizes {{ Company.Name }} to collect payments from {{ Method.Label }}.",
    defaultTextVersion: 1);
```

## Copies, Workflows and Background Tasks

- The signer gets the full text when it is granted and a confirmation when it is revoked; the payer's billing contact and billing managers get a copy too. E-mail kinds `PaymentAuthorizationCopy`, `PaymentAuthorizationPayerCopy` and `PaymentAuthorizationRevoked` of the group `Payment authorizations`. With **Notifications** on, people with an account also get the type **Payment authorizations** (`PaymentAuthorizationChanged`).
- Events **Payment Authorization Granted** and **Payment Authorization Revoked** give `PaymentAuthorizationId`, `PayerKind`, `PayerId`, `PayerName`, `Rail`, `SourceKind`, `SourceId`, `MaxAmount`, `Currency`, `Frequency` and `Status`. There is no task and no HTTP API.
- **Payment authorization follow-ups** (every minute) tells the observers; **Payment authorization upkeep** (hourly) closes unsigned ones and expires others. The nightly retention deletes an ended authorization with its signed copy after the years set when it ended, and leaves an audit row.

## Troubleshooting

| Symptom | Check |
|---|---|
| Every charge is refused | Still `Pending`, another `MethodReference` or payer, amount above `MaxAmount`, currency differs, or no source in `Sources` is covered. |
| Refused with `IsLimitReached` | The period's charges are used. A returned or refunded charge still counts. |
| The request is refused | A name, reference or description holds what looks like an account or card number. |
| No signed copy to download | The PDF can't write a character; see the certificate rules in `orchardcore-signatures`. The authorization is valid. |
| A saved method stopped working after its account changed | A bank account with other numbers gets a new method id, so the payer signs again. |

Related skills: `orchardcore-signatures`, `orchardcore-bank-debits`, `orchardcore-checkout`, `orchardcore-transactions`, `orchardcore-agreement-billing`.
