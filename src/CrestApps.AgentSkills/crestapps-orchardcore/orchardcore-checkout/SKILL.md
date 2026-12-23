---
name: orchardcore-checkout
description: Skill for the CrestApps Orchard Core Checkout framework (CrestApps.OrchardCore.Checkout, Checkout.TestProvider, Checkout.Api). Covers starting a checkout from a custom module with ICheckoutEngine and StartCheckoutRequest, steps and BillingItem lines through ICheckoutHandler, Reject and CheckoutRejectedException, completion, failure, cancel and expiry hooks, CheckoutFlowDisplayDriver, CheckoutSession and CheckoutInvoice, guest ownership, the payment ledger and compensation refunds, kept payment methods, the Test payments provider, discounts, coupons and the Coupons recipe step, tenders and balance ledgers, payment gates, delegated AI agent credentials and external 3-D Secure results, filling the Contact and Shipping steps from code (ICheckoutContactStep, ICheckoutFulfillmentStep), the Checkout API and its Report Builder data source. Use it when requests mention Orchard Core checkout, taking a payment from a custom module, checkout steps, coupons, kept cards, test payments, or a checkout that does not complete.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Checkout

Checkout is the one path that takes money in the CrestApps commerce suite. Orders, subscriptions, transaction pay links, installment plans, bookings and the point of sale all start a checkout session through `ICheckoutEngine`; payment providers settle it; handlers decide what a completed checkout means. It is not a storefront: a consuming module contributes what is bought and reacts to the outcome.

Related skills: `orchardcore-commerce` (suite map and API conventions), `orchardcore-payments` (provider contracts, Stripe, refunds, installment plans), `orchardcore-transactions` (the ledger of money owed), `orchardcore-pay-later` (offline methods), `orchardcore-carts` and `orchardcore-orders` (the `Order` reference type), `orchardcore-taxation`, `orchardcore-shipping`, `orchardcore-customers` (Contact step, store credit, points).

## Features

| Feature ID | Name | Adds | Depends on |
| --- | --- | --- | --- |
| `CrestApps.OrchardCore.Checkout` | Checkout | Engine, public checkout pages, payment endpoints, coupons, tenders, refund and reconciliation services, **Settings > Commerce > Checkout** | `CrestApps.OrchardCore.Commerce` |
| `CrestApps.OrchardCore.Checkout.TestProvider` | Test payments | Provider key `test` that confirms every payment without moving money | Checkout |
| `CrestApps.OrchardCore.Checkout.Api` | Checkout API | Checkout endpoints in the commerce JSON API (`api/commerce/v1`) | Checkout |
| `CrestApps.OrchardCore.Checkout.MailingLists` | Mailing List Welcome Coupon (separate bridge module **Checkout for Mailing Lists**) | A **Welcome coupon** card on mailing lists and one code per new subscriber through `ICouponIssuer` (see `orchardcore-mailing-lists`) | Checkout, `CrestApps.OrchardCore.MailingLists` |

Feature IDs are constants on `CheckoutConstants.Features` (`Area`, `TestProvider`, `Api`). Install `CrestApps.OrchardCore.Checkout` and at least one provider module (Stripe, Pay Later) in the web/startup project. A module that only builds on checkout references `CrestApps.OrchardCore.Checkout.Abstractions` (contracts) and, for step drivers, `CrestApps.OrchardCore.Checkout.Core`.

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.Checkout",
        "CrestApps.OrchardCore.Checkout.TestProvider"
      ],
      "disable": []
    }
  ]
}
```

Taxation needs no integration feature: with Taxation enabled a `[RequireFeatures]` startup replaces the no-op `ICheckoutTaxService`.

## Guidelines

- Every money-moving step goes through `ICheckoutEngine`. Never call a provider, `IPaymentAttemptStore` or the reconciliation service from your own controller, webhook or task.
- Identify your purchases with your own `ReferenceType` and filter on it in every handler: each `ICheckoutHandler` runs for every checkout on the tenant.
- Put what is charged on a `CheckoutFlowStep` as `BillingItem` lines in `ActivatingAsync`. A step with nothing to ask is `Conceal = true`; `Conceal` is `[JsonIgnore]`, so set it again in `InitializingAsync`.
- Fulfil in `CompletingAsync`. It runs only after every obligation is confirmed by its provider, inside the transaction that marks the session `Completed`. Throw to refuse: the writes roll back and the reconciliation sweep retries.
- Never mark your record paid from a session status. Mark it paid in `CompletingAsync`, and read your own record afterwards.
- Side effects that must not undo a paid checkout (emails, webhooks) belong in `CompletedAsync`, which swallows and logs exceptions.
- `StartCheckoutRequest.OwnerId` and the saved-card provider data keys are server-only; never take them from a request.
- `ReturnUrl` must be local (`Url.Action`, `Url.RouteUrl` or `~/`); anything else throws `ArgumentException`.
- To refuse a checkout while it is being created, call `context.Reject(error)` in `ActivatingAsync` instead of throwing: an exception a handler throws is logged and the next handler still runs.
- All recipe JSON uses `{ "steps": [...] }`; all C# classes are `sealed` except view models.

## Starting a checkout and handling the outcome

The shortest complete flow, verified against the Transactions pay-link controller, `OrderCheckoutHandler` and `TransactionSettlementCheckoutHandler`. A full module (manifest, record, controller, handler, return page, tests) is in [references/custom-checkout-example.md](references/custom-checkout-example.md).

```csharp
using CrestApps.OrchardCore.Checkout;
using CrestApps.OrchardCore.Checkout.Services;
using Microsoft.AspNetCore.Mvc;

// In a controller action:
var session = await _checkoutEngine.StartAsync(new StartCheckoutRequest
{
    ReferenceType = "RegistrationFee",
    ReferenceId = fee.Id,
    ReturnUrl = Url.Action(nameof(Show), new { feeId = fee.Id }),
    ReturnText = S["Back to my registration"],
    Title = S["Registration fee received"],
}, HttpContext.RequestAborted);

return RedirectToRoute(CheckoutConstants.RouteNames.Step, new
{
    sessionId = session.SessionId,
    step = session.CurrentStep,
});
```

```csharp
using CrestApps.OrchardCore.Checkout;
using CrestApps.OrchardCore.Checkout.Handlers;
using OrchardCore.Entities;

// Constructor (IRegistrationFeeStore _fees, IClock _clock, IStringLocalizer S) omitted; see the reference.
public sealed class RegistrationFeeCheckoutHandler : CheckoutHandlerBase
{
    private const string StepKey = "RegistrationFee";

    public override async Task ActivatingAsync(CheckoutFlowActivatingContext context)
    {
        var session = context.Session;

        if (session.ReferenceType != "RegistrationFee")
        {
            return;
        }

        var fee = await _fees.FindByIdAsync(session.ReferenceId);

        if (fee is null || fee.Status == RegistrationFeeStatus.Paid)
        {
            // Nothing is billed. The full example also refuses such a checkout in CompletingAsync.
            return;
        }

        session.Currency = fee.Currency;
        session.Steps.Add(new CheckoutFlowStep
        {
            Key = StepKey,
            Title = S["Registration fee"],
            Order = 0,
            Conceal = true,
            BillingItems =
            [
                new BillingItem { ItemId = fee.Id, Description = fee.Title, Amount = fee.Amount },
            ],
        });
    }

    public override Task InitializingAsync(CheckoutFlowInitializingContext context)
    {
        foreach (var step in context.Flow.Session.Steps.Where(step => step.Key == StepKey))
        {
            step.Conceal = true;
        }

        return Task.CompletedTask;
    }

    public override async Task CompletingAsync(CheckoutFlowCompletingContext context)
    {
        if (context.Flow.Session is not CheckoutSession { ReferenceType: "RegistrationFee" } session)
        {
            return;
        }

        // Every obligation is confirmed at this point. Throwing rolls the completion back.
        var fee = await _fees.FindByIdAsync(session.ReferenceId)
            ?? throw new InvalidOperationException($"Checkout '{session.SessionId}' pays for a missing fee.");

        fee.Status = RegistrationFeeStatus.Paid;
        fee.PaidUtc = _clock.UtcNow;
        fee.CheckoutSessionId = session.SessionId;

        // Written through the request's YesSql session; the engine commits it with the completion.
        await _fees.SaveAsync(fee);
    }
}

// Startup: services.AddScoped<ICheckoutHandler, RegistrationFeeCheckoutHandler>();
```

The Payment step is added for you (always last). The customer pays, lands on `Checkout/Confirmation/{sessionId}` headed with your `Title`, and **Continue** returns them to `ReturnUrl`.

### Handler lifecycle

| Hook | When | Use it to |
| --- | --- | --- |
| `ActivatingAsync(CheckoutFlowActivatingContext)` | Once, while `StartAsync` creates the session (`context.Session` is the `CheckoutSession`) | Add steps, billing items, `session.Currency`, `session.Put(...)` data; `context.Reject(error)` refuses the checkout |
| `ActivatedAsync` | After activation; the invoice is built | Read the first invoice |
| `InitializingAsync` / `InitializedAsync` | Every load | Re-conceal steps, per-request decisions (signed in or not) |
| `LoadingAsync` / `LoadedAsync` | Every load of the current step | Guard step transitions |
| `CompletingAsync` | All obligations confirmed, inside the completing transaction | Fulfil; throw to refuse and retry later |
| `CompletedAsync` | After the `Completed` status is committed | Notifications; failures are logged only |
| `FailedAsync` | Verification reports an obligation failed, session `Failed` (a decline at begin leaves the session open for another card) | Release what you held |
| `CanceledAsync(context.Reason)` | `ICheckoutEngine.CancelAsync` | Release what you held |
| `ExpiredAsync` | The sweep expired an abandoned session | Release what you held |

`CheckoutFlowContextBase.Flow.Session` is an `ICheckoutFlowSession`; cast it to `CheckoutSession` to read `ReferenceType`, `ReferenceId`, `OwnerId`, `SettlesExistingBalance` and the property bag. Read the invoice with `session.TryGet<CheckoutInvoice>(out var invoice)` (`OrchardCore.Entities`).

### `ICheckoutEngine`

| Member | Returns | Notes |
| --- | --- | --- |
| `StartAsync(StartCheckoutRequest)` | `CheckoutSession` (`Pending`) | Runs activating handlers, builds the invoice, saves; throws `CheckoutRejectedException` (`Errors`) and saves nothing when a handler rejected it |
| `BeginPaymentAsync(sessionId, BeginPaymentOptions)` | `PaymentBeginOutcome` | One durable `PaymentAttempt` per obligation, written before the provider is called; `Declined` and `ProviderErrorMessage` on a decline; `InvoiceChanged` when a gate rebuilt the invoice |
| `TryCompleteAsync(sessionId)` | `CheckoutCompletionResult` | Never blocks; `Status` is `Completed`, `AlreadyCompleted`, `Pending`, `Blocked` (`BlockingStepKey`), `Failed`, `Canceled` or `NotFound`; `IsCompleted` covers the first two |
| `CancelAsync(sessionId, reason)` | `CheckoutCompletionResult` | Cancels pending attempts at the provider |
| `ExpireAsync(sessionId)` | `CheckoutCompletionResult` | A session that already collected money is never expired |

`StartCheckoutRequest` also carries `References` (see below), `ReferenceVersionId`, `Contact` (`CheckoutContactInfo` for a guest), `PriceSelection` (applied before the flow is built) and `OwnerId` (an administrator or background task paying for a customer). `CheckoutSessionStatus` is `Pending`, `AwaitingProvider`, `PaymentPending`, `Completed`, `Failed`, `Canceled` or `Expired`.

A server-driven charge (no browser) is `StartAsync` with `OwnerId`, `BeginPaymentAsync` with `CheckoutPaymentDataKeys.ForOffSessionCharge(savedPaymentMethod)`, then `TryCompleteAsync`; cancel the session when the begin fails. The engine commits while charging, so reload any document you loaded before the call instead of saving the stale copy. See [references/custom-checkout-example.md](references/custom-checkout-example.md).

### Paying for several things at once

One checkout can pay several things of one reference type with one payment. Set `StartCheckoutRequest.References` (a list of `CheckoutReference` with `ReferenceType` and `ReferenceId`) instead of `ReferenceId`. The session keeps the list in `CheckoutSession.References`; its `ReferenceType` is the shared type and its `ReferenceId` is empty (do not set `ReferenceVersionId`). A list of one starts exactly the checkout `ReferenceType`/`ReferenceId` would. `StartAsync` throws `ArgumentException` before anything is saved when the entries mix reference types, repeat an id, or `ReferenceId` and `References` are both set.

The handler of the reference type reads `CheckoutSession.References` in `ActivatingAsync`, adds one billing item per entry, and calls `context.Reject(error)` when they cannot be paid together; `StartAsync` then throws `CheckoutRejectedException` with every reason in `Errors`. Transactions uses this to settle several outstanding transactions of one customer (see `orchardcore-transactions`). A refund of such a payment can name the one entry it gives back for: `RequestPaymentRefundContext.ReferenceType` and `ReferenceId` are copied onto the `PaymentRefund`.

```csharp
try
{
    var session = await _checkoutEngine.StartAsync(new StartCheckoutRequest
    {
        References = feeIds
            .Select(id => new CheckoutReference { ReferenceType = "RegistrationFee", ReferenceId = id })
            .ToList(),
        ReturnUrl = Url.Action(nameof(Index)),
        Title = S["Fees received"],
    }, HttpContext.RequestAborted);

    return RedirectToRoute(CheckoutConstants.RouteNames.Step, new { sessionId = session.SessionId, step = session.CurrentStep });
}
catch (CheckoutRejectedException ex)
{
    foreach (var error in ex.Errors)
    {
        await _notifier.ErrorAsync(H["{0}", error]);
    }

    return RedirectToAction(nameof(Index));
}
```

## Sessions, invoice and ledger

- `CheckoutSession` (an `Entity`): `SessionId`, the reference triple, `Currency`, `Status`, `OwnerId`, `Steps`, `SavedSteps` (`JsonObject`), `CurrentStep`, `SettlesExistingBalance`, `AcceptsDiscountsOnBalance`, `SavePaymentMethod`, `AnonymizedUtc`. Property bag entries include `CheckoutInvoice`, `CheckoutContactInfo`, `CheckoutShippingInfo`, `CheckoutReturnInfo`, `CheckoutDiscountScope`, `CheckoutTenderSelection`.
- `ICheckoutSessionStore`: `GetAsync` (ownership-checked, for customer-facing pages), `GetByReferenceAsync` (newest session for a reference), `ListByReferenceAsync`, `GetByCustomerAsync`, `GetManyAsync`. The last four do not enforce ownership; never resume a customer flow from them.
- `CheckoutInvoice` is rebuilt, never patched: `LineItems`, `Currency`, `InitialPaymentAmount`, `FirstRecurringPaymentAmount`, `Subtotals` by billing interval, `TaxAmount`, `TaxLines`, `TaxSnapshot`, `Discounts`, `Tenders`, `GrandTotal`, computed `AmountDue`. Every step is billed, including concealed ones. The currency comes from the session (set it in `ActivatingAsync`), else **Settings > Commerce > Checkout**.
- `BillingItem`: `ItemId`, `Description`, `Amount`, `Quantity`, `Plan` (`RecurringPlan` for a recurring line), `PriceId`, `ExcludeFromTax`, `ExcludeFromDiscounts`, `Sku`, tax codes, `ProductId`, `CategoryIds`.
- The ledgers live in Transactions: `PaymentAttempt` and `PaymentRefund` (`CrestApps.OrchardCore.Transactions.Models`) with `IPaymentAttemptStore` and `IPaymentRefundStore` (`CrestApps.OrchardCore.Transactions.Services`). `PaymentAttemptState` is `Created`, `Pending`, `Succeeded`, `Failed` or `Canceled`.
- `CheckoutReferenceTypes.Order` (`"Order"`) is the canonical order reference; `TransactionsConstants.ReferenceTypes.Transaction` (`"Transaction"`) settles a transaction.

Safety rules the engine enforces: an attempt is persisted before the provider is contacted; the provider reference is stored as soon as it returns; completion is driven from the browser poll, the provider webhook and the reconciliation sweep (`CheckoutReconciliationBackgroundTask`, every 5 minutes) under a session lock; a failing completing handler leaves the session `PaymentPending` for retry, never refunds; when one obligation fails the settled ones are refunded through `ICheckoutRefundService` (compensation, recorded in the refund ledger first). Money is compared with `Money.AreEqual` and rounded with `Money.Round` (`CrestApps.OrchardCore.Payments`); currency precision comes from `CurrencyScale`, now in `CrestApps.OrchardCore.Abstractions` (namespace `CrestApps.OrchardCore.Currencies`). Abandoned sessions expire after `CheckoutSettings.SessionLifetimeHours` (24).

## Payments an AI agent brings

An AI agent pays with a one-purchase credential its platform got from the buyer (a Stripe shared payment token, a Google Pay token) and there is no browser. Server code passes it to `ICheckoutEngine.BeginPaymentAsync` in the provider data:

| Key | Value |
| --- | --- |
| `CheckoutPaymentDataKeys.DelegatedCredential` (`delegatedCredential`) | The credential |
| `CheckoutPaymentDataKeys.DelegatedCredentialType` (`delegatedCredentialType`) | `DelegatedCredentialTypes`: `stripe_shared_payment_token`, `google_pay_token` or `test` |

A provider that charges such a credential on the server sets `PaymentProviderCapabilities.AcceptsDelegatedCredentials` and charges it in `BeginAsync` when the key is present (Stripe does, see `orchardcore-payments`; the test provider charges `tok_test_success`, declines `tok_test_decline`, and asks for 3-D Secure on `tok_test_3ds`). A bank that asks the buyer to approve is reported as `PaymentBeginOutcome.RequiresAuthentication` or `RequiresAction`, and the caller hands the buyer to the checkout.

**External 3-D Secure.** When the payer was authenticated outside the provider (by an ACP agent), server code writes a `ThreeDSecureResult` into the provider data with `CopyTo`: `ThreeDSecureOutcome` (only `authenticated`, `attempt_acknowledged` and `informational` allow payment, `ThreeDSecureResult.AllowsPayment`), `ThreeDSecureCryptogram` (28 base64 characters, 20 bytes), `ThreeDSecureElectronicCommerceIndicator` (`01`, `02`, `05`, `06`, `07`), `ThreeDSecureTransactionId`, `ThreeDSecureVersion` and optional `ThreeDSecureTransactionStatus`. `GetInvalidMember()` names the first invalid member. A provider that takes it sets `AcceptsExternalAuthentication`, reads `ThreeDSecureResult.From(context.ProviderData)`, and when the attempt already has a `ProviderReference` finishes that payment instead of starting another. Set `PaymentBeginResult.CardBrand` when known; the engine passes it on as `PaymentBeginOutcome.CardBrand`.

All these keys are server-only: `PaymentEndpoints.SanitizeProviderData` (using `CheckoutPaymentDataKeys.IsServerOnly`) drops them, with the off-session keys, from anything a browser or app sends. Agentic Commerce is the caller today (see `orchardcore-agentic-commerce`).

**Deferred payment methods.** A payment method whose capabilities say `DefersPayment` (the radio carries `data-defers-payment`) changes the payment step's label to **Due later** and the button to **Place order** (`checkoutPayment.initialize({ deferredSubmitLabel })`); the confirmation reads **Due later** for such a checkout and **Paid** for one a gateway charged.

## Filling steps from code

The Contact and Shipping steps can be saved from code (an API, an AI agent) with the same rules as their pages. Resolve the contract as an `IEnumerable` and use it only when present:

| Contract (Checkout.Abstractions) | Implemented by | Members |
| --- | --- | --- |
| `ICheckoutContactStep` | Customers (`CustomerCheckoutContactStep`) | `StepKey`; `SaveAsync(flow, CheckoutContactDetails)` saves the buyer's details and billing address when required, and marks the step done |
| `ICheckoutFulfillmentStep` | Shipping (`ShippingCheckoutFulfillmentStep`) | `StepKey`; `QuoteAsync(flow, address)` ways to ship, cheapest first, without saving; `GetPickupOptionsAsync(flow)`; `SaveAsync(flow, CheckoutFulfillmentChoice)` saves the choice, puts its cost on the checkout and marks the step done |

Both return a `CheckoutStepSaveResult` with errors per field. A step without a contract is finished by the buyer on the checkout page.

## Custom steps

Derive from `CheckoutFlowDisplayDriver` (`CrestApps.OrchardCore.Checkout.Core`) and register it with `services.AddDisplayDriver<CheckoutFlow, MyStepDriver>()`. It renders only while `StepKey` is the current step. Override `EditStepAsync` and `UpdateStepAsync`; on a valid post write `flow.Session.SavedSteps[StepKey] = new JsonObject { ... }`. The controller does not mark a step saved: the engine refuses completion (`Blocked`, `BlockingStepKey`) while a visible `CollectData = true` step has no `SavedSteps` entry, and the one-page layout keeps the payment section hidden. Shapes go in `Content` (and `Aside` on the payment step).

Built-in step keys: `CheckoutConstants.PaymentStepKey` (`Payment`), `CustomersConstants.ContactStepKey` (`Contact`), `TransactionsConstants.SettlementStepKey` (`TransactionSettlement`), `SubscriptionConstants.InstallmentPlans.CheckoutStepKey` (`ChooseHowToPay`), `business` (Accounts B2B, formerly `company`).

## Public checkout

| Route | Name (`CheckoutConstants.RouteNames`) |
| --- | --- |
| `GET/POST Checkout/{sessionId}/{step?}` | `Step` (`CheckoutStep`) |
| `GET Checkout/Confirmation/{sessionId}` | `Confirmation` |
| `POST checkout/{sessionId}/payment/begin` | `BeginPayment` |
| `POST checkout/{sessionId}/payment/status` | `PaymentStatus` |

- Pages resolve the session through the ownership-checked store. A guest checkout gets a 32-byte random token in the data-protected, HTTP-only `checkout_owner` cookie; only its SHA-256 hash is stored, compared in fixed time. IP and user agent are audit fields only.
- The payment JSON endpoints are rate limited, require a same-origin request (`Sec-Fetch-Site` or `Origin`), and drop `savePaymentMethod`, `offSession`, `savedCustomerReference` and `savedPaymentMethodReference` from browser provider data.
- Rate-limit groups for Orchard Core Rate Limiting: `checkout` and `checkout-payment` (`CheckoutConstants.RateLimitGroups`).
- A completed session redirects to its confirmation; a canceled, expired or failed one shows *This checkout is no longer available.* with the **Back** link.
- `CheckoutSettings` (**Settings > Commerce > Checkout**, group `checkout`): `DefaultPaymentMethod`, `Currency` (`USD`), `SessionLifetimeHours` (24), `Layout` (`Steps` or `OnePage`). Override the `CheckoutFlow` shape in a theme to restyle the frame.
- Nothing to pay (a free item, a 100% code, a gift card that covers it) completes with **Place order** and no provider.

## Test payments

`CrestApps.OrchardCore.Checkout.TestProvider` registers `TestCheckoutPaymentProvider` (key `test`) only in the Development environment, or when `CrestApps:Checkout:TestProvider:AllowOutsideDevelopment` is `true` in the tenant configuration (read at tenant start). It implements one-time, recurring, refund and saved-card contracts, reports amounts as authoritative in `GatewayMode.Testing`, and can settle an existing balance.

```json
{
  "OrchardCore": {
    "CrestApps": {
      "Checkout": {
        "TestProvider": {
          "AllowOutsideDevelopment": true
        }
      }
    }
  }
}
```

| Amount ends in (minor units, tax included) | Outcome |
| --- | --- |
| `02` | Declined at begin; the attempt fails |
| `05` | Pending for two minutes (`PendingSettlementDelay`), then the sweep completes it |
| `03` | An off-session charge of a kept card is refused as needing the cardholder's approval (`PaymentBeginResult.AuthenticationRequired`); a payment the payer makes themselves succeeds |
| `06`, `07`, `08`, `09` | Off-session charges only: processing for two minutes, then clears; clears, then is returned two minutes later (`R01`); is never answered; processing, then fails with `MethodInvalid` |
| anything else | Succeeds |

Pay a checkout in an automated test with two requests (carry the auth or `checkout_owner` cookie; a client that sends no `Origin` header passes the same-origin check):

```http
POST /checkout/{sessionId}/payment/begin
Content-Type: application/json

{ "providerKey": "test" }
```

```http
POST /checkout/{sessionId}/payment/status
```

The second returns `{ "status": "Completed", "completed": true, ... }` once the handlers have run.

## Kept payment methods

`ISavedPaymentMethodStore` (Checkout.Abstractions, registered by the Checkout feature) holds the payment methods (cards, bank accounts) each party kept for charges made without them present, whatever provider holds them. A party is a `PartyRef`: a user, an account or another party kind. When a checkout with `CheckoutSession.SavePaymentMethod` completes, `SavedPaymentMethodCheckoutHandler` keeps the payment method for the signed-in owner; guests keep nothing.

- Charge one with `ITransactionCommandService.ChargeSavedPaymentMethodAsync` (see `orchardcore-transactions`).
- A charge without the payer uses the payer's default payment method. A buyer who orders for an account is never charged on their own card for what the account owes.
- A suspended payment method (`SavedPaymentMethod.IsSuspended`) can't be charged; a scheduled charge waits.
- A payment can settle, fail or be returned days later. Its attempt stays open meanwhile, and nothing else is charged for the same debt.

The store's members, who pays, the payment methods page of an account and late payments are in [references/payment-methods-and-late-payments.md](references/payment-methods-and-late-payments.md). A provider's side is in `orchardcore-payments`; signed permission to charge is in `orchardcore-payment-authorizations`, and bank accounts in `orchardcore-bank-debits`.

## Report Builder data source

With **Data Pipelines Core** (`OrchardCore.DataPipelines.Core`) enabled, as the Report Builder does, Checkout registers the **Checkout** data source (`Checkout`). Rows are read newest first through the index; buyer contact details, card digits and provider references are never exposed. See `orchardcore-report-builder`.

| Data set | One row per | Permission |
| --- | --- | --- |
| `CheckoutSessions` | Checkout started, abandoned (`Expired`) ones included | `ManageOrders` |
| `Coupons` | Coupon | `ManageCoupons` |
| `CouponRedemptions` | Use of a coupon code | `ManageCoupons` |
| `SavedPaymentMethods` | Kept payment method | `ManageRefunds` |

Payments and refunds are in the Transactions data source.

## Permissions

| Permission | Grants |
| --- | --- |
| `ManageCheckoutSettings` | **Settings > Commerce > Checkout** |
| `ManageCoupons` | **Commerce > Coupons** and the coupon API (security critical) |
| `ManageOwnPaymentMethods` | The payment methods page of the parties a person pays for (Authenticated, only on a site where Checkout is first enabled) |

Payments and refunds screens use `ManageRefunds` from Transactions.

## Upgrading from 2.x

- There was no released checkout in 2.x; every purchase now runs through `ICheckoutEngine`. Subscriptions no longer has its own signup pipeline (see `orchardcore-subscriptions`).
- `PaymentAttempt`, `PaymentRefund`, their stores and indexes moved from `CrestApps.OrchardCore.Checkout.Models` to `CrestApps.OrchardCore.Transactions.Models` and `CrestApps.OrchardCore.Transactions.Core`; `CrestApps.OrchardCore.Commerce.Abstractions` is gone. Stored data is unchanged.
- Money is `decimal` everywhere; the `double` overloads were removed.
- The default payment method moved to the Checkout settings.
- Guest sessions are owned by the `checkout_owner` token, not by IP and user agent.

## AI Tools

With Orchard Core AI Agent (`CrestApps.OrchardCore.AI.Agent`) on, these tools can be ticked on an AI profile, an agent or a chat interaction, and the ones that ask for no approval on the MCP server. Each needs the permission of the matching admin action, checked for the person chatting on every call; `*` marks the ones that ask for approval.

- `listCoupons`, `getCoupon`, `saveCoupon`*, `deleteCoupon`*, `generateCouponCodes`*

The ready-made `marketing-agent` agent uses them, and a role needs **Access AI agent - *agent name*** to reach it in a chat.

See `orchardcore-ai-tools` and `orchardcore-ai-agent`.

## Troubleshooting

| Symptom | Cause |
| --- | --- |
| Checkout totals `0.00` and completes for nothing | Billing items were added to no step, or the invoice was built from an older version; add them on a step in `ActivatingAsync` |
| Payment step never reached | A visible `CollectData` step has no `SavedSteps` entry |
| Session stuck in `PaymentPending` | A completing handler throws; check the log, it is retried every sweep |
| `ArgumentException` from `StartAsync` | `ReturnUrl` is absolute or protocol-relative |
| Test method not offered | Not Development and `AllowOutsideDevelopment` is not set; a warning is logged at startup |
| Agent payment declined with `delegatedCredential` posted from a browser | Expected: server-only keys are dropped from browser and API provider data; only server code (Agentic Commerce) may set them |
| Begin endpoint returns 403 | Cross-site request (`Origin` host or `Sec-Fetch-Site` mismatch) |
| Charged twice concern | Begin is idempotent per obligation; a refreshed page resumes the same attempts |
| `CheckoutRejectedException` from `StartAsync` | A handler called `context.Reject`; show `Errors` to the buyer (for example transactions of different customers or currencies) |
| 500 when saving a deployment plan with the **Coupons** step | Fixed in 3.0 (#1228); a custom deployment step that overrides `Category` or `Title` with a `LocalizationSource` must mark them `[JsonIgnore]` on Orchard Core `4.0.0-preview-19272`, which CrestApps.OrchardCore uses. Later Orchard Core declares them as static members of `IDeploymentStepDescriptor`, which are never serialized (see `orchardcore-deployments`) |
