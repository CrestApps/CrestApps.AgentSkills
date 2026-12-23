# Plaid Bank Account Linking

The Plaid module (`CrestApps.OrchardCore.Plaid`, feature **Plaid Bank Account Linking**) is Banking's first `IBankAccountLinkProvider` (name `Plaid`) and the tenant's one Plaid setup other modules share. Its second feature, **Plaid Transfer** (`CrestApps.OrchardCore.Plaid.Transfer`), is a disbursement provider that sends ACH through Plaid (see [Plaid Transfer](#plaid-transfer)). Banking owns the pages and never names a vendor. Projects: `CrestApps.OrchardCore.Plaid.Abstractions` (`IPlaidClient`, `IPlaidWebhookHandler`, `IPlaidCredentialsProvider`, `IPlaidLinkSite`, the models, `PlaidApiException`, `PlaidConstants`), `CrestApps.OrchardCore.Plaid.Core` (HTTP client, webhook verifier, webhook fan-out, link provider, item store, observer, bank account webhook handler; `AddPlaidCore()`) and `CrestApps.OrchardCore.Plaid` (settings, the `BankAccountLink_Plaid` shape, the webhook endpoint, migration). Plaid has no official .NET library; the module calls its JSON API with the named `HttpClient` `Plaid`.

## Set it up

1. In the Plaid dashboard copy the client id and secret of the environment. Ask Plaid for Auth in Production.
2. Under **Tools > Security > Secrets**, add a text secret such as `Plaid.Secret` (`PlaidConstants.DefaultSecretName`). Its value comes from configuration (`OrchardCore:Secrets:Plaid.Secret`) or the secret editor, never from a recipe.
3. Under **Settings > Plaid** (`ManagePlaidSettings`; cards **Credentials**, **Webhook** and **Connection test**, plus **Transfer** with Plaid Transfer on), choose the environment (`Sandbox` or `Production`), enter the client id, pick the secret and save. **Test the connection** asks Plaid for a link token. When the host supplies the keys (an `IPlaidCredentialsProvider`), the page says so instead of showing the fields.
4. With a Content Security Policy, allow `https://cdn.plaid.com` for scripts and `https://*.plaid.com` for frames: the `plaid-link` resource is CDN-only.

```json
{
  "steps": [
    { "name": "Feature", "enable": [ "OrchardCore.Secrets", "CrestApps.OrchardCore.Plaid" ], "disable": [] },
    { "name": "Secrets", "Secrets": [ { "Name": "Plaid.Secret", "Store": "Database" } ] },
    {
      "name": "Settings",
      "PlaidSettings": { "Environment": "Sandbox", "ClientId": "your-client-id", "SecretName": "Plaid.Secret" }
    }
  ]
}
```

Changing the environment needs that environment's secret.

## Where people link

| Page | Route | Permission |
|---|---|---|
| **Banking > My bank accounts**, **Add**: **Link your bank with Plaid** (new account) | `banking/my-accounts/link/{provider}` | `ManageOwnBankAccounts` |
| **Banking > My bank accounts**, **Edit**: **Link your bank with Plaid instead** (replaces the numbers) | `banking/my-accounts/link/{provider}/{id}` | `ManageOwnBankAccounts`, own accounts |
| Admin account page action bar (secondary): **Link with Plaid** | `banking/accounts/link/{id}/{provider}` | `ManageBankAccounts` |

## The flow

1. `/link/token/create` with products `auth`, country `US`, depository checking and savings, the tenant's webhook URL, and `client_user_id` = SHA-256 of the tenant name and user id (Plaid never sees a user id, name or email). The token is never stored.
2. Plaid Link runs in the `BankAccountLink_Plaid` shape; `onSuccess` posts `{ publicToken, accountId, institutionName }` as Banking's `clientResult`.
3. `/item/public_token/exchange` (never retried), then `/auth/get` for the account's ACH numbers, subtype and mask.
4. Banking's `IBankAccountService.ApplyLink` saves the numbers and sets `Verified` with `VerificationMethod` = `Plaid`.
5. `/item/remove` at once, unless the account number is tokenized.

`PRODUCT_NOT_READY`, a missing number or any Plaid error refuses the link with Plaid's `display_message` and removes the item. Micro-deposit flows are not used: the person types the numbers or uses a prenote instead.

## Tokenized numbers and kept items

Banks that give Plaid a tokenized account number (such as Chase, PNC, US Bank) keep the item as a `PlaidItem` in the `Plaid` collection (`PlaidItemIndex`: `ItemId`, `BankAccountId`), one per bank account (`IPlaidItemStore.ListByItemIdAsync` lists an item's), with the access token protected by `ISensitiveValueProtector` (purpose `CrestApps.OrchardCore.Plaid.AccessToken`). `PlaidBankAccountObserver` drops it when the account is deleted, closed or given typed numbers, and removes the item at Plaid only when no other bank account is still linked to it. Plaid Transfer keeps items too, made from typed numbers (`PlaidItem.ForTransfer`). Kept items are never in a recipe or deployment.

## Webhook

`POST /plaid/webhook` (route `CrestApps.Plaid.Webhook`, anonymous) is sent to Plaid with each link token, so linked items need nothing entered in the dashboard. Plaid Transfer's webhook is not tied to an item: set the Transfer webhook in the Plaid dashboard to the URL the **Webhook** card shows.

1. The `Plaid-Verification` JWT is checked (`ES256`, key by `kid` from `/webhook_verification_key/get` cached a day, `iat` within five minutes, `request_body_sha256` equal to the body hash). Otherwise 400. Bodies over 64 KB are refused.
2. The body is stored in the provider webhook inbox (`IProviderWebhookInbox`, provider `Plaid`, handler `plaid-webhook`); delivery id is the body's SHA-256, so resends are stored once. A `TRANSFER` webhook always has the same body (it only says new events exist), so its delivery id also hashes the `Plaid-Verification` header and each signed send is its own delivery (`PlaidWebhookEndpoint.DeliveryId`). See `orchardcore-webhooks`.
3. `PlaidWebhookInboxHandler` hands every webhook to every registered `IPlaidWebhookHandler` (the signature was checked once, in step 1). Every handler runs even when another throws; a failure is then rethrown so the inbox dispatches the webhook again, so handlers must be idempotent.
4. The module's own `PlaidBankAccountWebhookHandler` acts on `ITEM: USER_PERMISSION_REVOKED`, and `ITEM: USER_ACCOUNT_REVOKED` for a linked account, by setting each account that still has the number the bank made for Plaid to `Failed` and dropping its item. An account whose numbers are newer keeps its status. Linking the bank again verifies it again.

## Plaid Transfer

The **Plaid Transfer** feature (`CrestApps.OrchardCore.Plaid.Transfer`, `PlaidConstants.Features.Transfer`; depends on Plaid Bank Account Linking and Banking's Disbursements) is a second ACH `IDisbursementProvider` next to the bank file: `Name` `PlaidTransfer` (`PlaidConstants.TransferProviderName`), display name **Plaid Transfer (ACH)**, method `Ach`. A disbursement only says `Ach`; the provider is chosen on **Banking > Disbursements** with **Batch to send by Plaid Transfer (ACH)**, then the batch is released on **Banking > Disbursement batches**. Payroll creates its net pay disbursements only while Direct Deposit is on, so enable both to pay staff this way.

Releasing a batch (`PlaidTransferDisbursementProvider.SubmitAsync`):

1. Refuses the whole batch when Plaid has no keys, the currency isn't USD, the arrival date is past, or today is more than `MaxDaysEarly` days before the arrival date (Plaid sends at once).
2. Checks every payee account first (it exists with numbers, is checking or savings, is `Verified`, isn't a prenote), so a batch that can't all go sends nothing. Test entries (prenotes) go in bank files only.
3. Finds the Plaid item of each account: a kept item of the current environment (from Plaid Link, which keeps one only for a tokenized number, or one made earlier for transfers), else, when `SendToAccountsEnteredByNumber` is on, reveals the number (an audited reveal) and calls `/transfer/migrate_account`. The new item is kept as a `PlaidItem` with `ForTransfer = true` (item id `transfer:{accountId}`) for the next batch, and `PlaidBankAccountObserver` lets it go when other numbers are typed over the account.
4. Per disbursement, `/transfer/authorization/create` then `/transfer/create`: type `credit`, network `same-day-ach` or `ach`, ACH class `ppd` for a person and `ccd` for a business payee (`IsBusinessPayee`), the disbursement id as the authorization's idempotency key, the batch's entry description (else the source account's `CompanyEntryDescription`, else `PAYMENT`), and metadata `disbursement_id` and `batch_id`. Releasing again after a failure never pays twice.
5. A declined authorization or a refusal about one account (`ITEM_ERROR`, `TRANSFER_ERROR`) fails that disbursement with Plaid's reason. Any other refusal before the first transfer leaves the batch unsent; a `/transfer/create` answer with no transfer id throws, so the batch stays `Releasing` until someone checks the Plaid dashboard.
6. Keeps the transfer id as the disbursement's `TraceNumber`.

| Setting (`PlaidTransferSettings`, **Transfer** card) | Meaning |
| --- | --- |
| `SameDayAch` (**Send by same day ACH**) | Same Day ACH instead of standard ACH; costs more, lower limit per transfer |
| `SendToAccountsEnteredByNumber` (**Pay accounts entered by number**) | Pay accounts that have no kept Plaid item through account migration, which Plaid enables on request |
| `MaxDaysEarly` (**Send at most this many days early**) | 0 to 10, default 3 |
| `LedgerId` (**Plaid Ledger ID**) | The Plaid Ledger the money leaves from; empty for the default |

```json
{
  "steps": [
    { "name": "Feature", "enable": [ "CrestApps.OrchardCore.Banking.DirectDeposit", "CrestApps.OrchardCore.Plaid.Transfer" ], "disable": [] },
    {
      "name": "Settings",
      "PlaidTransferSettings": { "SameDayAch": true, "SendToAccountsEnteredByNumber": true, "MaxDaysEarly": 2, "LedgerId": null }
    }
  ]
}
```

With CrestApps Recipes on, `PlaidTransferSettingsSchema` describes the settings to the `Settings` step.

**Settlements and returns.** `PlaidTransferEventSync` reads `/transfer/event/sync` from the last event id it saved (in the `Plaid` collection), under the distributed lock `Plaid:TransferEvents`, when Plaid sends `TRANSFER: TRANSFER_EVENTS_UPDATE` (`PlaidTransferWebhookHandler`, an `IPlaidWebhookHandler`) and every 30 minutes (background task **Plaid transfer events**, `PlaidTransferEventSyncBackgroundTask`). It finds each credit transfer's disbursement by trace number: `settled` or `funds_available` settles a `Submitted` one, `returned` marks it `Returned` with the bank's return code, `failed` and `cancelled` close it as `Failed` or `Canceled`. A released batch with nothing left `Submitted` or `Batched` is then settled. Set the Transfer webhook in the Plaid dashboard; without it, the timer still catches up.

## HTTP

Credentials go in the `PLAID-CLIENT-ID` and `PLAID-SECRET` headers, with `Plaid-Version: 2020-09-14`. The standard resilience handler retries only the calls safe to repeat (`/link/token/create`, `/auth/get`, `/accounts/get`, `/transactions/sync`, `/institutions/get_by_id`, `/item/webhook/update`, `/item/remove`, `/webhook_verification_key/get`, and for Plaid Transfer `/transfer/authorization/create` with an idempotency key, `/transfer/create` and `/transfer/event/sync`); `/item/public_token/exchange` and `/transfer/migrate_account` are never retried. Errors become `PlaidApiException` (`error_type`, `error_code`, `request_id`); tokens, numbers and bodies are never logged.

## Sharing Plaid with other modules

A tenant has one Plaid client id and secret and one webhook endpoint. A module that needs Plaid (an accounting app's bank feed, for example) depends on the `CrestApps.OrchardCore.Plaid` feature (`PlaidConstants.Features.Plaid`), references `CrestApps.OrchardCore.Plaid.Abstractions`, and keeps its own records (connections, transactions).

| Seam | Use |
|---|---|
| `IPlaidClient` | `CreateLinkTokenAsync`, `ExchangePublicTokenAsync`, `GetAccountsAsync` (accounts with balances), `SyncTransactionsAsync` (`PlaidTransactionsSyncRequest`: `AccessToken`, `Cursor`, `Count`, `AccountId`), `GetInstitutionAsync`, `UpdateItemWebhookAsync` (`/item/webhook/update`, such as moving an item's webhooks to this tenant's endpoint), `RemoveItemAsync`, `IsConfiguredAsync`. Throws `InvalidOperationException` when Plaid isn't set up and `PlaidApiException` on Plaid errors. |
| `IPlaidLinkSite` | `CreateLinkTokenRequestAsync(userId)` builds a request with an opaque `client_user_id`, the site's name and language and this tenant's webhook URL; set `Products` (such as `["transactions"]`), `AccountFilters`, `CountryCodes`, `TransactionsDaysRequested` or `AccessToken` (update mode). `GetWebhookUrlAsync()` works outside a request too, from the site's **Base URL**. |
| `IPlaidWebhookHandler` | `services.AddPlaidWebhookHandler<T>()`; `HandleAsync(PlaidWebhookContext)` gets every verified webhook (`Webhook.WebhookType`, `WebhookCode`, `ItemId`, `AccountId`..., and the exact `Payload`). Return at once for items you don't own. |
| `IPlaidCredentialsProvider` | `services.AddPlaidCredentialsProvider<T>()` replaces the default (settings plus secret), registered before or after the Plaid feature; return `null` to turn Plaid off for the tenant. |

```csharp
using CrestApps.OrchardCore.Plaid.Models;
using CrestApps.OrchardCore.Plaid.Services;

public sealed class BankFeedWebhookHandler : IPlaidWebhookHandler
{
    private readonly IBankFeedQueue _queue;

    public BankFeedWebhookHandler(IBankFeedQueue queue)
    {
        _queue = queue;
    }

    public async Task HandleAsync(PlaidWebhookContext context, CancellationToken cancellationToken = default)
    {
        if (!context.Is("TRANSACTIONS", "SYNC_UPDATES_AVAILABLE"))
        {
            return;
        }

        // Idempotent: queuing the same item twice syncs once from its saved cursor with IPlaidClient.SyncTransactionsAsync.
        await _queue.EnqueueSyncAsync(context.Webhook.ItemId, cancellationToken);
    }
}

// services.AddPlaidWebhookHandler<BankFeedWebhookHandler>();
```

## Another host

`AddPlaidCore()` registers everything except `IPlaidCredentialsProvider` (reads `PlaidSettings` and the secret, registered only when no other provider is) and `IPlaidLinkSite` (builds the link token request from the current request), which the module provides and another host can replace. `AddPlaidTransferCore()`, called after it, registers the Plaid Transfer disbursement provider, the transfer event sync and its webhook handler; the module's Transfer startup adds the settings card and the background task.
