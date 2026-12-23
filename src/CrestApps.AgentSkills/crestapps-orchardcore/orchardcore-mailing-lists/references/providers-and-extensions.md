# Mailing List Providers and Extensions

## Mailchimp

A preview: its client is tested against a mocked API only, so try it on a test audience first.

1. Create an API key in Mailchimp and save it as an Orchard Core text secret, such as `Mailchimp.ApiKey` (**Security > Secrets**).
2. In **Settings > Mailing lists**, choose the secret in **API key secret**. Fill in **Server prefix** (such as `us21`) only when the key doesn't end with it. Save, then **Test the connection**.
3. In a list's editor set **Where the list lives** to **Mailchimp** and save. The **Mailchimp** card then shows; choose the audience, save, and **Register the webhook** (the site must be reachable over HTTPS).

```json
{
  "steps": [
    {
      "name": "Settings",
      "MailchimpSettings": { "SecretName": "Mailchimp.ApiKey", "ServerPrefix": "us21" }
    },
    {
      "name": "MailingLists",
      "MailingLists": [
        {
          "ItemId": "4ml00000000000000000000002",
          "Name": "store-news",
          "DisplayText": "Store news",
          "ProviderName": "Mailchimp",
          "Confirmation": "Provider",
          "Properties": {
            "MailchimpListSettings": {
              "AudienceId": "a1b2c3d4e5",
              "Tags": [ "website-signup" ],
              "SendNameMergeFields": true,
              "MergeFields": { "WelcomeCode": "WCODE", "WelcomeCodeExpires": "WCODEEND" }
            }
          }
        }
      ]
    }
  ]
}
```

- Leave the webhook properties out of recipes: their secrets are protected with the site's own keys, so register the webhook again on another site.
- A pending member of a list the site confirms isn't sent until subscribed, so nobody gets two confirmation e-mails.
- An address Mailchimp holds as unsubscribed is set to pending there, so Mailchimp asks the person again.
- Erasing deletes the address permanently: Mailchimp never lets it be imported again.
- Moving a list to Mailchimp, or to another audience, sends every member in the background. The old audience is not cleaned.

## Welcome coupon

With `CrestApps.OrchardCore.Checkout.MailingLists`, the list editor has a **Welcome coupon** card, kept in the list's `Properties.MailingListWelcomeCoupon`:

| Property | Default | Notes |
|---|---|---|
| `IsEnabled` | `false` | |
| `CouponId`, `CouponCode` | | The template coupon. The code finds it when the ID is another site's. Prefer a coupon with `OnlyGeneratedCodes` |
| `Prefix` | `WELCOME-` | Capital letters, digits, dashes, 12 at most |
| `ValidForDays` | 30 | 1 to 3,650; empty follows the coupon's end |
| `Timing` | `AfterVerification` | Or `AtSignup` |
| `Delivery` | `Email` | `Provider` needs the provider to keep the `WelcomeCode` field for the list (for Mailchimp, mapped to a merge field) |

Each mailbox gets one code per list, ever; signing up again or using an alias gives no second code. Templates read `{{ Values.WelcomeCode }}`, `{{ Values.WelcomeCodeUrl }}` and `{{ Values.WelcomeCodeExpires }}`.

## Extension points

| Contract | Register with | Use |
|---|---|---|
| `IMailingListProvider` | `services.AddMailingListProvider<T>()` | A place a list lives |
| `IMailingListBatchProvider` | On the same class | `MaxBatchSize`, `UpsertBatchAsync` for many upserts in one call |
| `IMailingListProfileFieldMapping` | On the same class | Which profile fields the provider keeps for a list |
| `IMailingListMemberObserver` | `services.AddMailingListMemberObserver<T>()` | React to sign-up, subscribe, verify, unsubscribe and erase |
| `IMailingListProfileFieldProvider` | `TryAddEnumerable(ServiceDescriptor.Scoped<...>())` | Names the values you write to `MailingListMember.Fields` |
| `IMailingListSettingsValidator` | `TryAddEnumerable(ServiceDescriptor.Scoped<...>())` | Checks settings you keep in `MailingList.Properties`, in the editor and recipes |
| `DisplayDriver<MailingList>` | `services.AddDisplayDriver<MailingList, T>()` | Adds a card to the list editor |

### A custom provider

`PushAsync` must be safe to call twice, and returns failures rather than throwing. The capabilities are `ConfirmsAddresses`, `MapsProfileFields` and `ReportsChanges`; declare only what you implement.

```csharp
public sealed class ContosoMailingListProvider : IMailingListProvider
{
    private readonly ContosoClient _client;

    internal readonly IStringLocalizer S;

    public ContosoMailingListProvider(
        ContosoClient client,
        IStringLocalizer<ContosoMailingListProvider> stringLocalizer)
    {
        _client = client;
        S = stringLocalizer;
    }

    // Stored on each list: never rename it.
    public string Name => "Contoso";

    public LocalizedString DisplayName => S["Contoso"];

    public MailingListProviderCapabilities Capabilities => MailingListProviderCapabilities.ReportsChanges;

    // While false, member changes wait in the outbox and use up no attempt.
    public Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default)
        => _client.HasKeyAsync(cancellationToken);

    public async Task<MailingListPushResult> PushAsync(MailingList list, MailingListMember member, MailingListPushKind kind, CancellationToken cancellationToken = default)
    {
        if (kind == MailingListPushKind.Upsert && member.Status == MailingListMemberStatus.Pending)
        {
            // The site confirms the address first.
            return MailingListPushResult.Success();
        }

        var response = kind switch
        {
            MailingListPushKind.Erase => await _client.DeleteAsync(member.NormalizedEmail, cancellationToken),
            MailingListPushKind.Unsubscribe => await _client.UnsubscribeAsync(member.NormalizedEmail, cancellationToken),
            _ => await _client.UpsertAsync(member.NormalizedEmail, member.Contact?.Name, cancellationToken),
        };

        return response.Succeeded
            ? MailingListPushResult.Success(response.Id)
            : MailingListPushResult.Failure(response.Error, canRetry: response.IsTransient);
    }

    public Task<MailingListProviderChangePage> GetChangesAsync(MailingList list, DateTime sinceUtc, string cursor, CancellationToken cancellationToken = default)
        => _client.GetChangesAsync(list, sinceUtc, cursor, cancellationToken);
}
```

Webhook handlers call `IMailingListMemberService.ApplyProviderChangeAsync(MailingListProviderChange)` with the provider's own event time in `OccurredUtc`: a change older than the member's last status change is ignored. Keep API keys in Orchard Core Secrets and store only the secret's name.

### An observer

Observers run inside the member service's unit of work and must not commit. Skip `context.Silent` changes before you give anything.

```csharp
public sealed class WelcomeGuideObserver : MailingListMemberObserverBase
{
    public override Task VerifiedAsync(MailingListMemberContext context)
    {
        if (!context.Silent)
        {
            context.Additions.Values["GuideUrl"] = "https://contoso.com/guide";
        }

        return Task.CompletedTask;
    }
}
```

The confirmation or welcome e-mail then has `{{ Values.GuideUrl }}`. Set `context.RequestsVerification = true` in `SignedUpAsync` to hold an offer back until the address is verified, and `context.RequestsProviderPush = true` when the provider must receive new profile fields after a change it reported.
