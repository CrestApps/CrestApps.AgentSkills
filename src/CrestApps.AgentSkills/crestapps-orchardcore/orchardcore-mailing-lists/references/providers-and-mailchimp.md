# Providers, the Provider Outbox and Mailchimp

A provider decides where a mailing list lives. The built-in **Local** provider (`LocalMailingListProvider`, shown as **This site**) keeps the list on the site; an outside provider gets every member change through a durable outbox and reports its own changes back. The site always keeps every member and the evidence of consent. Mailchimp (`CrestApps.OrchardCore.MailingLists.Mailchimp`) is the reference provider.

## The Contract

`IMailingListProvider` (namespace `CrestApps.OrchardCore.MailingLists.Services`), registered with `services.AddMailingListProvider<T>()` (scoped, `TryAddEnumerable`):

| Member | Implement |
|---|---|
| `Name` | Permanent technical name stored on each list's `ProviderName`. Never rename it |
| `DisplayName` | `LocalizedString` shown in **Where the list lives** |
| `Capabilities` | `MailingListProviderCapabilities` flags you really implement |
| `IsConfiguredAsync` | Whether the tenant's connection is usable. While false, changes wait (no attempt used) and reconciliation skips the list |
| `GetDestination(list)` | Where the list's members go (default: the provider's `Name`). Return `null` while the list isn't set up there (no remote list chosen): changes wait. A changed value resends the members in the background (`MailingLists.ProviderResync`) |
| `PushAsync(list, member, kind)` | Send one change (`MailingListPushKind.Upsert`, `Unsubscribe`, `Erase`). Must be safe to call twice |
| `GetChangesAsync(list, sinceUtc, cursor)` | A `MailingListProviderChangePage` (`Changes`, `NextCursor`, `null` on the last page). Return `MailingListProviderChangePage.Empty` without `ReportsChanges` |

| Capability | Effect |
|---|---|
| `ConfirmsAddresses` | The list's **The provider sends its own confirmation e-mail** works: a pending member is pushed and the provider reports the confirmation (`Verified = true`). Without it, such a list falls back to the site's double opt-in |
| `MapsProfileFields` | The provider writes `MailingListMember.Fields` (such as the welcome coupon's `WelcomeCode`) to its own fields. Without it, the site e-mails the code |
| `ReportsChanges` | The daily reconciliation calls `GetChangesAsync` |

Optional companions, implemented on the same class:

- `IMailingListBatchProvider` (`MaxBatchSize`, `UpsertBatchAsync(list, members)`) takes queued upserts of one list together; members it returns no result for are pushed one by one.
- `IMailingListProfileFieldMapping` (`Maps(list, fieldName)`) says which profile fields it keeps per list; callers use `provider.MapsProfileField(list, name)`.

## What the Outbox Does for You

- Queues a `MailingListSyncItem` in the same unit of work as each member change (never for a local list) and marks the member `SyncState.Pending`.
- Sends after the commit, then every minute (**Send mailing list changes to providers**, up to 10 batches of `SyncBatchSize`). Each push runs in its own scope with the list and member read fresh; the result is written under the member's lock and changes only the sync fields.
- `Failure(error, canRetry: true)` retries with back-off from 1 minute, doubling, to 6 hours; after `SyncMaxAttempts` (8) or `canRetry: false` the member is **Not synced** with your error text (shown to admins: say what to fix, never include a key). **Retry sync** (`IMailingListMemberService.RetrySyncAsync`) queues it again.
- A provider not registered (feature off) or not configured makes changes wait every 5 minutes without using an attempt (**Waiting for the provider**). An `Erase` waits too, and the outbox passes a stand-in member with `NormalizedEmail` and the last `ProviderMemberId`.
- A queued `Unsubscribe` that runs after the person signed up again and confirmed sends nothing.
- **Reconcile mailing lists with providers** (daily, `40 3 * * *`) pages `GetChangesAsync` up to 200 pages per list, applying each through `ApplyProviderChangeAsync`. The run's start becomes the next `sinceUtc`; a run that throws keeps the old one. The first run reads the last day.

`ApplyProviderChangeAsync(MailingListProviderChange)` (`ListId`, `Email`, `NewEmail`, `Status`, `Verified`, `Name`, `ProviderMemberId`, `Reason`, `OccurredUtc`) ignores a change older than the member's `StatusChangedUtc`, follows the transition table (a `Cleaned` address must confirm on the site), creates a new member only as `Subscribed` or `Pending` and silently (no welcome offer), records the marketing opt-in for `Verified`, and pushes nothing back unless an observer sets `RequestsProviderPush`.

Rules for your mapping:

- Set `OccurredUtc` to the service's own event time; use the received time only when it gives none.
- A bounce is `Status = Cleaned` with the reason. Never record a consent opt-out for it.
- `Verified = true` only for the service's own confirmed double opt-in. From reconciliation, a subscribed member is verified only on a list whose `Confirmation` is `Provider`.

## Push Mapping

| Member or kind | Push |
|---|---|
| `Pending`, list `Confirmation == Provider` | Add as pending; the service sends its confirmation |
| `Pending`, the site confirms | Nothing (`Success`): the member reaches the service once subscribed |
| `Subscribed` | Upsert on a stable key (the normalized address), status set only for a new address |
| `Unsubscribed`, or kind `Unsubscribe` | Unsubscribe an existing contact; "not found" is success |
| `Cleaned` | Nothing |
| kind `Erase` | Permanent delete; "not found" is success |

## A Provider of Your Own

The example keeps a list at a fictional "Contoso Mail" service. `IContosoMailApi` stands for your own HTTP client (a named `HttpClient` with `AddStandardResilienceHandler`, the API key read per request from an Orchard Core text secret and sent in a header only).

```csharp
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using CrestApps.Core;
using CrestApps.OrchardCore.MailingLists.Models;
using CrestApps.OrchardCore.MailingLists.Services;
using CrestApps.OrchardCore.Webhooks;
using Microsoft.Extensions.Localization;

namespace MyCompany.OrchardCore.MailingLists.ContosoMail;

// Your own client of the service's API.
public interface IContosoMailApi
{
    Task<bool> HasApiKeyAsync(CancellationToken cancellationToken);

    Task<ContosoMailResponse> UpsertContactAsync(string listKey, string email, string name, CancellationToken cancellationToken);

    Task<ContosoMailResponse> SetStatusAsync(string listKey, string email, string status, CancellationToken cancellationToken);

    Task<ContosoMailResponse> DeleteContactAsync(string listKey, string email, CancellationToken cancellationToken);

    Task<ContosoMailChanges> GetChangesAsync(string listKey, DateTime sinceUtc, string cursor, CancellationToken cancellationToken);
}

public sealed record ContosoMailResponse(int StatusCode, string ContactId, string Error);

public sealed record ContosoMailChange(string Email, string Status, string Name, string ContactId, DateTime ChangedUtc);

public sealed record ContosoMailChanges(IReadOnlyList<ContosoMailChange> Items, string NextCursor);

// Kept in the list's Properties, so it travels with the MailingLists recipe step.
public sealed class ContosoMailListSettings
{
    public string ListKey { get; set; }
}

public sealed class ContosoMailMailingListProvider : IMailingListProvider
{
    public const string ProviderName = "ContosoMail";

    private readonly IContosoMailApi _api;

    internal readonly IStringLocalizer S;

    public ContosoMailMailingListProvider(IContosoMailApi api, IStringLocalizer<ContosoMailMailingListProvider> stringLocalizer)
    {
        _api = api;
        S = stringLocalizer;
    }

    public string Name => ProviderName;

    public LocalizedString DisplayName => S["Contoso Mail"];

    public MailingListProviderCapabilities Capabilities => MailingListProviderCapabilities.ReportsChanges;

    public Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default)
        => _api.HasApiKeyAsync(cancellationToken);

    // Null while no remote list is chosen: the outbox keeps the list's changes waiting.
    public string GetDestination(MailingList list)
        => list.TryGet<ContosoMailListSettings>(out var settings) && !string.IsNullOrWhiteSpace(settings?.ListKey)
            ? settings.ListKey.Trim()
            : null;

    public async Task<MailingListPushResult> PushAsync(MailingList list, MailingListMember member, MailingListPushKind kind, CancellationToken cancellationToken = default)
    {
        var listKey = GetDestination(list);

        if (listKey is null)
        {
            return MailingListPushResult.Failure(S["Choose the Contoso Mail list on the list's card."], canRetry: true);
        }

        ContosoMailResponse response;

        if (kind == MailingListPushKind.Erase)
        {
            response = await _api.DeleteContactAsync(listKey, member.NormalizedEmail, cancellationToken);
        }
        else if (kind == MailingListPushKind.Unsubscribe || member.Status == MailingListMemberStatus.Unsubscribed)
        {
            response = await _api.SetStatusAsync(listKey, member.NormalizedEmail, "unsubscribed", cancellationToken);
        }
        else if (member.Status == MailingListMemberStatus.Subscribed)
        {
            response = await _api.UpsertContactAsync(listKey, member.NormalizedEmail, member.Contact?.Name, cancellationToken);
        }
        else
        {
            // Pending (the site confirms) or Cleaned: nothing to send.
            return MailingListPushResult.Success(member.ProviderMemberId);
        }

        return response.StatusCode switch
        {
            >= 200 and < 300 => MailingListPushResult.Success(response.ContactId ?? member.ProviderMemberId),
            404 when kind != MailingListPushKind.Upsert || member.Status != MailingListMemberStatus.Subscribed
                => MailingListPushResult.Success(member.ProviderMemberId),
            408 or 429 or >= 500 => MailingListPushResult.Failure(response.Error, canRetry: true),
            _ => MailingListPushResult.Failure(response.Error, canRetry: false),
        };
    }

    public async Task<MailingListProviderChangePage> GetChangesAsync(MailingList list, DateTime sinceUtc, string cursor, CancellationToken cancellationToken = default)
    {
        var listKey = GetDestination(list);

        if (listKey is null)
        {
            return MailingListProviderChangePage.Empty;
        }

        // Let a missing connection throw, so the reconciliation keeps its cursor and reads the same changes next time.
        var page = await _api.GetChangesAsync(listKey, sinceUtc, cursor, cancellationToken);

        return new MailingListProviderChangePage
        {
            Changes = page.Items.Select(item => ToChange(list, item)).Where(change => change is not null).ToList(),
            NextCursor = page.NextCursor,
        };
    }

    internal static MailingListProviderChange ToChange(MailingList list, ContosoMailChange item)
    {
        if (string.IsNullOrWhiteSpace(item?.Email))
        {
            return null;
        }

        return new MailingListProviderChange
        {
            ListId = list.ItemId,
            Email = item.Email,
            Name = item.Name,
            ProviderMemberId = item.ContactId,
            Status = item.Status switch
            {
                "subscribed" => MailingListMemberStatus.Subscribed,
                "unsubscribed" => MailingListMemberStatus.Unsubscribed,
                "bounced" => MailingListMemberStatus.Cleaned,
                _ => null,
            },
            // The service's own time, so a late webhook never undoes a newer change on the site.
            OccurredUtc = item.ChangedUtc,
        };
    }
}

public sealed class ContosoMailListSettingsValidator : IMailingListSettingsValidator
{
    internal readonly IStringLocalizer S;

    public ContosoMailListSettingsValidator(IStringLocalizer<ContosoMailListSettingsValidator> stringLocalizer)
    {
        S = stringLocalizer;
    }

    public Task<IReadOnlyList<ValidationResult>> ValidateAsync(MailingList list, CancellationToken cancellationToken = default)
    {
        var errors = new List<ValidationResult>();

        // Only your own lists. An empty key is allowed: the list's changes wait until a remote list is chosen.
        if (string.Equals(list.GetProviderName(), ContosoMailMailingListProvider.ProviderName, StringComparison.Ordinal) &&
            list.TryGet<ContosoMailListSettings>(out var settings) &&
            !string.IsNullOrEmpty(settings?.ListKey) &&
            !settings.ListKey.All(char.IsLetterOrDigit))
        {
            errors.Add(new ValidationResult(S["The Contoso Mail list key holds letters and digits only."], [nameof(ContosoMailListSettings.ListKey)]));
        }

        return Task.FromResult<IReadOnlyList<ValidationResult>>(errors);
    }
}

public sealed class ContosoMailWebhookPayload
{
    public string ListId { get; set; }

    public ContosoMailChange Change { get; set; }
}

public sealed class ContosoMailWebhookInboxHandler : IProviderWebhookInboxHandler
{
    public const string HandlerName = "contosomail-mailing-list-webhook";

    private readonly IMailingListManager _lists;
    private readonly IMailingListMemberService _members;

    public ContosoMailWebhookInboxHandler(IMailingListManager lists, IMailingListMemberService members)
    {
        _lists = lists;
        _members = members;
    }

    public string TechnicalName => HandlerName;

    // ApplyProviderChangeAsync ignores a change older than the member's last status change, so a replay is harmless.
    public WebhookHandlerReplaySafety ReplaySafety => WebhookHandlerReplaySafety.NaturallyIdempotent;

    public async Task HandleAsync(string payload, CancellationToken cancellationToken = default)
    {
        var delivery = JsonSerializer.Deserialize<ContosoMailWebhookPayload>(payload, JsonSerializerOptions.Web);

        if (delivery?.ListId is null)
        {
            throw new InvalidDataException("The Contoso Mail webhook payload could not be read.");
        }

        var list = await _lists.FindByIdAsync(delivery.ListId, cancellationToken);

        if (list is null || !string.Equals(list.GetProviderName(), ContosoMailMailingListProvider.ProviderName, StringComparison.Ordinal))
        {
            return;
        }

        if (ContosoMailMailingListProvider.ToChange(list, delivery.Change) is { } change)
        {
            await _members.ApplyProviderChangeAsync(change, cancellationToken);
        }
    }
}
```

Register in the feature's startup (the feature depends on `MailingListsConstants.Features.MailingLists`, `WebhooksConstants.Feature.ProviderInbox` and `OrchardCoreFeatureIds.Secrets`):

```csharp
using CrestApps.OrchardCore.MailingLists.Services;
using CrestApps.OrchardCore.Webhooks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrchardCore.Modules;

namespace MyCompany.OrchardCore.MailingLists.ContosoMail;

public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        // ContosoMailApi is your implementation of IContosoMailApi.
        services.AddScoped<IContosoMailApi, ContosoMailApi>();
        services.AddMailingListProvider<ContosoMailMailingListProvider>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IMailingListSettingsValidator, ContosoMailListSettingsValidator>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IProviderWebhookInboxHandler, ContosoMailWebhookInboxHandler>());
    }
}
```

Also build, as Mailchimp does:

- **The list card**: a `DisplayDriver<MailingList>` whose `Edit` returns `null` unless `list.ProviderName` is yours, with its own prefix, storing settings with `list.Put(new ContosoMailListSettings { ... })`. Never call `AddModelError` in it; validate in the `IMailingListSettingsValidator`.
- **The connection card**: a site display driver on the `mailing-lists` settings group (`MailingListsConstants.SettingsGroupId`), shown to `ManageMailingListSettings`, plus `services.AddSiteSettingsPermission(MailingListsConstants.SettingsGroupId, MailingListsPermissions.ManageMailingListSettings)`. Keep the API key in Orchard Core Secrets and store only the secret's name.
- **The webhook endpoint**: an anonymous `MapPost` route such as `mailing-lists/contosomail/webhooks/{listId}/{secret}` with antiforgery disabled. Cap the body, compare the URL secret in constant time, verify the service's signature, then `IProviderWebhookInbox.AcceptAsync(new ProviderWebhookInboxDelivery { ProviderName, DeliveryId, HandlerName, Payload })`. Answer 200 for `ProviderWebhookInboxAcceptanceStatus.Accepted` and `Duplicate`, 503 otherwise so the service retries. The inbox's background task dispatches anything not dispatched after the response. Register the service's webhook for changes made by people and admins only, never for your own API calls.

## Mailchimp

| | |
|---|---|
| Feature | `CrestApps.OrchardCore.MailingLists.Mailchimp` (**Mailing Lists Mailchimp (Preview)**; tested against a mocked API only, try it on a test audience first) |
| Provider name | `Mailchimp` (`MailchimpConstants.ProviderName`) |
| Capabilities | `ConfirmsAddresses`, `MapsProfileFields`, `ReportsChanges`; also `IMailingListBatchProvider` and `IMailingListProfileFieldMapping` |
| Destination | The list's audience id (`MailchimpListSettings.AudienceId`) |

### Connection

1. In Mailchimp create an API key (it never expires and opens the whole account).
2. Save it as an Orchard Core **text secret**, for example `Mailchimp.ApiKey` (`MailchimpConstants.DefaultSecretName`).
3. On **Settings > Mailing Lists**, in the **Mailchimp** card, choose the secret in **API key secret** and fill **Server prefix** (such as `us21`) only when the key has no data-center suffix. Save, then click **Test the Connection**.

`MailchimpSettings` (`SecretName`, `ServerPrefix`) is a site setting; the key is read per request through `IMailchimpCredentialsProvider`, so a rotated secret is used at once. An empty `SecretName` turns Mailchimp off.

```json
{
  "steps": [
    {
      "name": "Settings",
      "MailchimpSettings": {
        "SecretName": "Mailchimp.ApiKey",
        "ServerPrefix": "us21"
      }
    }
  ]
}
```

### A List in Mailchimp

Set **Where the list lives** to **Mailchimp**, save, then fill the **Mailchimp** card (`MailchimpMailingListDisplayDriver`, kept as `MailchimpListSettings` in the list's properties):

| Property | Default | Meaning |
|---|---|---|
| `AudienceId` | | The audience. Changing it forgets the webhook and resends the members to the new audience |
| `Tags` | | Added to every member pushed, plus the member's own `Tags` |
| `SendNameMergeFields` | `true` | Name in `FNAME` and `LNAME`, and name changes read back |
| `MergeFields` | | Profile field to merge tag, such as `WelcomeCode` to `WCODE` (up to 10 capital letters, digits, `_`). **Create the Merge Field in Mailchimp** adds one |
| `WebhookId`, `WebhookUrlSecret`, `WebhookSigningSecret`, `WebhookRegisteredUtc` | | The registered webhook; secrets protected with the purpose `MailchimpConstants.WebhookSecretPurpose`. Leave them out of hand-written recipes and register again after moving a list to another site |

| Action | Route (under the admin prefix) | Permission |
|---|---|---|
| **Test the Connection** | `POST mailing-lists/mailchimp/test` | `ManageMailingListSettings` |
| **Create the Merge Field in Mailchimp** | `POST mailing-lists/mailchimp/{listId}/merge-field` | `ManageMailingLists` |
| **Register the Webhook** | `POST mailing-lists/mailchimp/{listId}/webhook` | `ManageMailingLists` |

Whether Mailchimp sends the confirmation e-mail is the list's own **Confirm sign-ups** (`Confirmation = Provider`).

### Pushes

The member's id at Mailchimp is its subscriber hash (MD5 of the lower-case address). Pending on a provider-confirmed list is `PUT /lists/{audience}/members/{hash}` with `status_if_new = pending`; subscribed is the same with `subscribed`, the merge fields, then the tags call; unsubscribed is a `PATCH` to `unsubscribed` on an existing member; `Erase` is `delete-permanent` (Mailchimp never lets the address be imported again). An upsert sets the status only for a new address; an address Mailchimp holds as unsubscribed, cleaned or archived is moved to `pending`, so Mailchimp asks for confirmation before mailing it again. Batches add up to 500 new addresses per call (`update_existing = false`). A 4xx other than 408 and 429 is final; timeouts, 408, 429, 5xx and a broken circuit retry. At most 3 Mailchimp calls run at once per tenant.

### Webhooks

**Register the Webhook** creates one webhook for `subscribe`, `unsubscribe`, `profile`, `cleaned` and `upemail` from the `user` and `admin` sources (not `api`), at the site's base URL plus `mailing-lists/mailchimp/webhooks/{listId}/{secret}` (`MailchimpConstants.WebhookRoutePattern`). Mailchimp must reach the site over HTTPS. The anonymous endpoint refuses bodies over 64 KB (413), answers 404 for an unknown list or a wrong URL secret, checks `X-Mailchimp-Signature` within 5 minutes when Mailchimp returned a signing secret (401), stores the delivery in the provider webhook inbox (handler `mailchimp-mailing-list-webhook`, delivery id the SHA-256 of the list id and the body) and answers 200, or 503 when the inbox is busy.

| Event | Change applied by `MailchimpWebhookInboxHandler` |
|---|---|
| `subscribe` | Subscribed and verified; a new address is added silently |
| `unsubscribe` | Unsubscribed with Mailchimp's reason |
| `cleaned` | Cleaned; no consent opt-out is recorded |
| `profile` | The name, when the list sends name merge fields |
| `upemail` | The new address, when the list has no member with it |

The daily reconciliation reads `GET /lists/{id}/members?since_last_changed=...` 500 members a page (`archived` reads as unsubscribed). The meter `CrestApps.OrchardCore.MailingLists.Mailchimp` counts `crestapps.mailing_lists.mailchimp.webhooks` by `result` and `type`.
