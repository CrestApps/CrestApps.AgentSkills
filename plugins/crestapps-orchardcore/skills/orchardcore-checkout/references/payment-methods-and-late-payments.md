# Kept Payment Methods and Late Payments

## The store

`ISavedPaymentMethodStore` keeps one `CustomerPaymentMethod` per owner and payment method: `Owner` (`OwnerKind`, `OwnerId`), `PaymentMethod` (provider key, references, brand, last four digits, expiry, `GatewayMode`, `IsSuspended`), `IsDefault`, `AddedById` and `LastChargedUtc`. The card or bank account itself stays with the provider.

| Member | Use |
| --- | --- |
| `ListAsync(owner)`, `FindAsync(owner, id)`, `GetDefaultAsync(owner)` | Owner-scoped lookups; an id from a browser never reaches another party's |
| `FindByIdAsync(id)` | Any owner's; server code must check `Owner` itself |
| `SaveAsync`, `SetDefaultAsync`, `MarkChargedAsync` | Keep a payment method, or change it |
| `RemoveAsync`, `RemoveAllAsync` | Forget it here. The provider isn't asked to delete it |

```csharp
var owner = new PartyRef(PartyKinds.User, userId);
var method = await _savedPaymentMethods.GetDefaultAsync(owner, cancellationToken);

if (method is null || method.PaymentMethod.IsSuspended)
{
    // Ask the payer to pay instead.
}
```

- The overloads that take the owner as a string are obsolete; they mean the user with that id.
- **Test and live.** Each mode has its own default. A payment method of the other mode is never charged. A provider with two modes registers an `ICheckoutGatewayModeProvider`.
- **Suspended.** A provider that must check a payment method again (Pay by Bank Account) saves it with `IsSuspended`. It keeps its ID, `GetDefaultAsync` still returns it, `SetDefaultAsync` refuses it, and a scheduled charge waits instead of using another payment method.

## Who pays

A charge without the payer present (saved card charges, automatic invoices, installments) looks in this order and charges the first default it finds:

1. The transaction's payer (`Transaction.PayerKind`, `PayerId`), such as the account an invoice is billed to.
2. The parties `IPaymentMethodOwnerResolver.GetOwnersAsync(payer)` returns. The default adds the party named in the payer's `PartyBillingProfile.PaymentMethodOwner`.

The user who owns the transaction pays with their own payment methods only when it names no payer, or when they are the payer. A buyer who orders for an account is never charged on their own card, also when the account keeps none. A charge that names no payment method uses the default of the day it is charged.

## An account's payment methods

People who manage a party's billing (`PartyAccess.Billing`) see **Account payment methods** in the storefront account menu, at `account/billing/{kind}/{id}/payment-methods`, with **Make default**, **Remove** and **Add a payment method**. The payment methods belong to the account and stay when the person who added them leaves.

They need **Manage the saved payment methods of the parties you pay for** (`ManageOwnPaymentMethods`). The Authenticated role gets it only when Checkout is first enabled, so on an upgraded site grant it under **Access control > Roles**.

A provider offers itself there with `ICheckoutPaymentMethodSetupProvider`: `BeginSetupAsync` returns `PaymentMethodSetupResult.Kept(method)` or `Redirect(url)`, and `CompleteSetupAsync` must ask its gateway which owner and user the setup was begun for, because the returned query comes from the browser.

## Payments that settle or fail later

| What the provider says | What happens |
| --- | --- |
| Accepted and settling (`PaymentStatus.Processing`) | The attempt stays `Pending` with `SettlingUtc`. Nothing is paid yet |
| Not known whether money was taken (`PaymentBeginResult.Unresolved`) | The attempt stays `Pending` with `IsUnanswered`, and is looked up or repeated with the same idempotency key |
| Refused, with a `PaymentFailureKinds` value | The attempt is `Failed`. `Retryable` retries after 1, 3 and 5 days; the other kinds ask the payer |
| Taken back by the payer's bank | The attempt is `Returned`, and what it paid is owed again |

While an attempt is open, nothing else is charged for the same debt. Report a late outcome from a webhook or a sweep with `IPaymentResolutionService`:

| Method | Does |
| --- | --- |
| `ClearedAsync` | Verifies with the provider and completes the checkout |
| `FailedAsync` | Verifies, then fails the attempt with its kind |
| `ReturnedAsync` | Marks the attempt `Returned`, records a payment issue and raises `IPaymentEvent.PaymentReturnedAsync` |
| `CheckAsync(sessionId)` | Asks the providers about a checkout's open payments |

```csharp
var result = await _resolution.ReturnedAsync(new PaymentResolutionContext
{
    PaymentAttemptId = attemptId,
    FailureKind = PaymentFailureKinds.Retryable,
    ReasonCode = "R01",
    Reason = "Insufficient funds",
}, cancellationToken);

// NotFound and TryAgain aren't handled: answer with an error so the notice is delivered again.
return result.IsHandled ? Results.Ok() : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
```

Every call can be repeated and come in any order. A charge unanswered for a day, or settling for ten, becomes a payment issue a person decides (`PaymentResolutionOptions.UnansweredAfter`, `SettlingAfter`, `SettlingAfterByProvider`).

Try the cases with the test provider's amounts ending in `06` to `09` (see the skill's test payments).

## Related skills

`orchardcore-payments`, `orchardcore-transactions`, `orchardcore-payment-authorizations`, `orchardcore-bank-debits` and `orchardcore-agreement-billing`.
