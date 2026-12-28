---
name: orchardcore-mailing-lists
description: Skill for the CrestApps Orchard Core Mailing Lists modules (CrestApps.OrchardCore.MailingLists, .SignupWidget, .Mailchimp and CrestApps.OrchardCore.Checkout.MailingLists). Covers lists and members, single, double and provider opt-in, verification links, proof of consent, the sign-up widget, the provider outbox and reconciliation, the Mailchimp provider with its API key in Secrets, welcome coupons, e-mail templates, admin menus, permissions, the MailingLists and MailingListMembers recipe and deployment steps, workflow activities, member import, reports, campaigns and broadcasts to a list, settings and extension points. Use this skill when requests mention a newsletter, subscribers, double opt-in, a sign-up form, an audience, welcome offers, Mailchimp or another list provider. Strong matches include MailingList, MailingListMember, IMailingListMemberService, IMailingListProvider, IMailingListMemberObserver, AddMailingListProvider, MailingListSignupPart and MailchimpSettings.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Mailing Lists

## Lists, Members and Sign-ups

You are an Orchard Core expert. Generate accurate setup, recipes and extension code for the CrestApps Mailing Lists modules. The module manages lists, members and the evidence of consent. It does not write newsletters: a local list is sent with a Marketing campaign or an Email Messaging Channel broadcast (both run on Outreach), and a list kept at an outside provider is sent from the provider's own tools.

### Guidelines

- Install `CrestApps.OrchardCore.MailingLists` (and `CrestApps.OrchardCore.MailingLists.Mailchimp` or `CrestApps.OrchardCore.Checkout.MailingLists` when needed) in the web/startup project. Extension code references `CrestApps.OrchardCore.MailingLists.Abstractions` (namespaces `CrestApps.OrchardCore.MailingLists`, `.Models`, `.Services`).
- Set the site's base URL (**Settings > General**) and Orchard Core Email first. Without a base URL no confirmation, claim or welcome e-mail is sent, because every link is built on it.
- Change members only through `IMailingListMemberService`, so the lock, consent, observers, provider outbox and timeline all run. Never save a `MailingListMember` yourself.
- Show the same message whatever `SubscribeAsync` returns, so a form can't reveal who is on a list.
- An address that left a list comes back only through a new sign-up by the person, never through an admin addition, import or recipe step.
- Mailing Lists works without commerce. The welcome coupon is a separate Checkout bridge feature.
- All recipe JSON must be wrapped in `{ "steps": [...] }`.
- All C# classes must use the `sealed` modifier, except View Models.

### Features

| Feature | ID | Depends on |
|---|---|---|
| Mailing Lists | `CrestApps.OrchardCore.MailingLists` | `CrestApps.OrchardCore.Consent` (see `orchardcore-consent`), CrestApps Resources, `OrchardCore.Email`, `CrestApps.OrchardCore.EmailOutbox` (see `orchardcore-email-outbox`) |
| Mailing List Sign-up Widget | `CrestApps.OrchardCore.MailingLists.SignupWidget` | Mailing Lists, `OrchardCore.Widgets`, `OrchardCore.RateLimits` |
| Mailing Lists Mailchimp (Preview) | `CrestApps.OrchardCore.MailingLists.Mailchimp` | Mailing Lists, `CrestApps.OrchardCore.ContactCenter.ProviderInbox`, `OrchardCore.Secrets` |
| Mailing List Welcome Coupon | `CrestApps.OrchardCore.Checkout.MailingLists` | `CrestApps.OrchardCore.Checkout`, Mailing Lists |

Integrations turn on with their feature: Timeline (**History** on a member's page), Workflows, Recipes and Deployment, CrestApps Recipes (schemas), Data Pipelines Core (report data source), Content Transfer (member import), Marketing (campaigns to a list) and the Email Messaging Channel (broadcasts to a list, bounces mark members Cleaned).

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.MailingLists",
        "CrestApps.OrchardCore.MailingLists.SignupWidget"
      ],
      "disable": []
    }
  ]
}
```

## Admin Menu

| Menu | Route | Permission |
|---|---|---|
| **Mailing lists > Lists** | `Admin/mailing-lists` | `ViewMailingListMembers` |
| List editor (**Add mailing list**, **Edit**) | `Admin/mailing-lists/create`, `Admin/mailing-lists/edit/{id}` | `ManageMailingLists` |
| Members of a list | `Admin/mailing-lists/{listId}/members` | `ViewMailingListMembers` |
| **Add member** | `Admin/mailing-lists/{listId}/add-member` | `ManageMailingListMembers` |
| A member, **Download proof of consent** | `Admin/mailing-lists/{listId}/members/{id}` | `ViewMailingListMembers` |
| **Settings > Mailing lists** | `Admin/Settings/mailing-lists` (e-mail templates, proof of consent, Mailchimp connection) | `ManageMailingListSettings` |

Member bulk actions are **Unsubscribe**, **Send a new confirmation link**, **Retry sync** (lists at an outside provider) and **Erase (privacy request)**.

| Permission | Name | Implied by |
|---|---|---|
| `ManageMailingLists` | Manage mailing lists | |
| `ManageMailingListMembers` | Manage the members of mailing lists | `ManageMailingLists` |
| `ViewMailingListMembers` | View the members of mailing lists | `ManageMailingListMembers` |
| `ManageMailingListSettings` | Manage the mailing lists settings | |

Only Administrator gets them by default. Sending to a list, in a campaign or a broadcast, also needs `ManageMailingLists`.

## Model

Lists, members and the provider outbox are in the `MailingLists` YesSql collection.

| `MailingList` property | Default | Notes |
|---|---|---|
| `Name` | | Technical name, unique: letters, digits, dashes, underscores, starts with a letter |
| `DisplayText`, `Description` | | What people see |
| `ProviderName` | `Local` | Where the list lives (`Local`, `Mailchimp`, or a custom provider's name) |
| `Confirmation` | `Email` | `None` (single opt-in), `Email` (the site's double opt-in), `Provider` (the provider confirms) |
| `SkipConfirmationForVerifiedUsers` | `true` | A signed-in user with that confirmed account e-mail joins at once |
| `ConfirmationLinkLifetime` | 7 days | 1 hour to 30 days |
| `ConsentText` | | Each member keeps the wording and its version (`ConsentTextVersion`) |
| `ShowOnPreferencesPage` | `false` | Offers the list to everyone on the e-mail preferences page |
| `SendWelcomeEmail` | `true` | A welcome offer is e-mailed even when this is off |
| `IsEnabled` | `true` | Off: no sign-ups, not offered, not a campaign audience |

`MailingListMember` is one address on one list: `Contact` (`Email`, `Name`), `Status`, `EmailVerifiedUtc`, `Source`, `SourceName` (sign-up place), `Consent` (evidence), `SyncState`, `Fields` (profile fields other features fill) and `Tags`.

| From | To |
|---|---|
| `Pending` | `Subscribed`, `Unsubscribed`, `Cleaned` |
| `Subscribed` | `Unsubscribed`, `Cleaned` |
| `Unsubscribed` | `Pending`, or `Subscribed` when proved by the account or the provider |
| `Cleaned` (address bounces) | `Pending` only |

## Signing People Up

`SubscribeAsync` returns `Subscribed`, `ConfirmationSent`, `AlreadySubscribed` or `Refused`.

```csharp
public sealed class NewsletterSignup
{
    private readonly IMailingListManager _lists;
    private readonly IMailingListMemberService _members;

    public NewsletterSignup(IMailingListManager lists, IMailingListMemberService members)
    {
        _lists = lists;
        _members = members;
    }

    public async Task SignUpAsync(string email, string name, CancellationToken cancellationToken)
    {
        var list = await _lists.FindByNameAsync("weekly-news", cancellationToken);

        if (list is null)
        {
            return;
        }

        await _members.SubscribeAsync(new MailingListSubscribeRequest
        {
            ListId = list.ItemId,
            Email = email,
            Name = name,
            Source = MailingListMemberSources.Api,
            SourceName = "registration",
            ConsentForm = "/register",
        }, cancellationToken);
    }
}
```

- An address with a `Marketing` opt-out on file always confirms first, also on a single opt-in list. An opt-out of every purpose refuses the sign-up.
- An address that left the list or bounced always confirms again, also on a single opt-in list, unless the signed-in person's confirmed account proves it. Aliases of one mailbox share the confirmation cap.
- Confirming records a `Marketing` opt-in, which clears the address's earlier marketing opt-out.
- The confirmation link opens `mailing-lists/verify?token=...`; only the **Confirm** button's POST verifies, so mail scanners never subscribe anyone.
- `Silent = true` sends no e-mail and gives no welcome offer. `Status` sets the state without confirmation (admin additions and imports).

### Sign-up widget

The feature adds the `MailingListSignup` widget with `MailingListSignupPart`: `ListIds` (one joins at once, several show as checkboxes), `Heading`, `Text`, `ButtonLabel`, `AskForName`, `SourceName` (**Sign-up place**) and `SuccessMessage`. The form is protected by a trap field, ReCaptcha when configured, and the `MailingListSignup` rate limit group (10 sign-ups in 10 minutes per client). Behind a proxy set up Reverse Proxy, or all visitors share one limit.

## E-mail Templates

Kinds in the `MailingLists` group: `mailing-list-confirm`, `mailing-list-welcome` and `mailing-list-claim` (verify the address on a list without confirmation to get a held-back offer). Edit them in **Settings > Mailing lists**; they are kept in `MailingListEmailSettings` (`Layout`, `Templates` by kind with `IsEnabled`, `Subject`, `Body`). Templates read `{{ Content }}`, `{{ Subject }}`, `{{ SiteName }}`, `{{ List.Name }}`, `{{ Member.Name }}`, `{{ Member.Email }}`, `{{ Links.Verify }}`, `{{ Links.Unsubscribe }}`, `{{ Values.* }}` and `{{ Blocks }}`. Keep `{{ Links.Unsubscribe }}` in each.

## Workflows

| Activity | Kind | Notes |
|---|---|---|
| `MailingListMemberSubscribedEvent`, `MailingListMemberVerifiedEvent`, `MailingListMemberUnsubscribedEvent` | Event | Input `ListId`, `ListName`, `MemberId`, `Email`, `Name`, `Status`, `Source`, `SourceName` |
| `SubscribeToMailingListTask` | Task | **Mailing list** (ID or technical name), **E-mail**, **Name**, **Sign-up place**, all Liquid. Outcomes `Done`, `Failed` |
| `UnsubscribeFromMailingListTask` | Task | Empty list means every list. Outcomes `Done`, `Failed` |

With the Subscribe task any Orchard Core form can sign people up, for example with `{{ Request.Form.email }}`.

## Recipes and Deployment

| Step | Payload | Matched by |
|---|---|---|
| `MailingLists` | `MailingLists` | `ItemId` |
| `MailingListMembers` | `Members` | `ItemId`, then list and address. Sends nothing and never brings back a member who left |

```json
{
  "steps": [
    {
      "name": "MailingLists",
      "MailingLists": [
        {
          "ItemId": "4ml00000000000000000000001",
          "Name": "weekly-news",
          "DisplayText": "Weekly news",
          "Description": "Our news and offers, every Friday.",
          "ProviderName": "Local",
          "Confirmation": "Email",
          "ConfirmationLinkLifetime": "7.00:00:00",
          "ConsentText": "Yes, send me the weekly news. I can unsubscribe at any time.",
          "ShowOnPreferencesPage": true,
          "SendWelcomeEmail": true,
          "IsEnabled": true
        }
      ]
    },
    {
      "name": "MailingListMembers",
      "Members": [
        {
          "ItemId": "4mm00000000000000000000001",
          "ListId": "4ml00000000000000000000001",
          "Contact": { "Email": "john.smith@contoso.com", "Name": "John Smith" },
          "Status": "Subscribed",
          "Source": "Import",
          "SourceName": "trade-fair",
          "Consent": {
            "Text": "Yes, send me the weekly news. I can unsubscribe at any time.",
            "Form": "Trade fair 2026",
            "AgreedUtc": "2026-11-02T09:28:00Z"
          }
        }
      ]
    }
  ]
}
```

The deployment steps are **Mailing lists** and **Mailing list members** (personal data, so only when someone adds it). `MailingListEmailSettings`, `MailingListConsentSettings` and `MailchimpSettings` travel in the `Settings` step (deployment steps **Mailing list e-mail templates**, **Mailing list consent settings** and **Mailchimp settings**).

## Settings and Background Tasks

`appsettings.json`, section `OrchardCore:CrestApps:MailingLists` (a tenant's own file uses `CrestApps:MailingLists`): `SyncBatchSize` (25), `SyncMaxAttempts` (8), `PendingRetentionDays` (30), `ConfirmationCap` (3 confirmation e-mails per address and list, 0 turns it off) and `ConfirmationCapMinutes` (15).

**Proof of consent** (`MailingListConsentSettings.RemoteAddressMode`) says how the visitor's network address is kept: `Hashed` (default), `Encrypted`, `PlainText` or `Disabled`.

| Background task | Schedule | Does |
|---|---|---|
| Send mailing list changes to providers | Every minute | Sends the provider outbox; first try is right after the request |
| Reconcile mailing lists with providers | `40 3 * * *` | Reads each provider's changes since the last run |

## Sending, Importing and Reporting

- **Campaigns** (Marketing on): the campaign's **Send to** offers **The members of a mailing list**. In the `MarketingCampaigns` step set `AudienceKind` to `MailingList` and `MailingListId`. Members are not customers, so use `{{ Recipient.Name }}` in the message.
- **Broadcasts** (Email Messaging Channel on): **Send to** lists the enabled mailing lists. The sending address must support the one-click `List-Unsubscribe` header.
- **Import** (Content Transfer on): the target `MailingLists.MailingListMember` reads the columns `List`, `Email`, `Name`, `Status`, `Source` and `Tags`. It is always silent.
- **Reports** (`OrchardCore.DataPipelines.Core` on): data source `MailingLists`, data set `MailingListMembers`.

Related skills: `orchardcore-consent`, `orchardcore-email-outbox`, `orchardcore-marketing`, `orchardcore-omnichannel-messaging`, `orchardcore-checkout` (coupons) and `orchardcore-content-transfer`.

## Extension Points

| Contract | Register with | Use |
|---|---|---|
| `IMailingListProvider` (optional `IMailingListBatchProvider`, `IMailingListProfileFieldMapping` on the same class) | `services.AddMailingListProvider<T>()` | A place a list lives |
| `IMailingListMemberObserver`, or the base class `MailingListMemberObserverBase` | `services.AddMailingListMemberObserver<T>()` | React to sign-up, subscribe, verify, unsubscribe and erase, and give welcome offers |
| `IMailingListProfileFieldProvider` | `TryAddEnumerable(ServiceDescriptor.Scoped<...>())` | Names the values you write to `MailingListMember.Fields` |
| `IMailingListSettingsValidator` | `TryAddEnumerable(ServiceDescriptor.Scoped<...>())` | Checks settings you keep in `MailingList.Properties`, in the editor and recipes |
| `DisplayDriver<MailingList>` | `services.AddDisplayDriver<MailingList, T>()` | Adds a card to the list editor |

- [Providers and Mailchimp](references/providers-and-mailchimp.md): the provider contract, the outbox, a complete custom provider, and Mailchimp's setup, pushes and webhooks.
- [Welcome offers](references/welcome-offers.md): observers, profile fields and the welcome coupon.
- [Recipes and integrations](references/recipes-and-integrations.md): Mailchimp and member recipes, workflows, campaigns, broadcasts, reports, imports, unsubscribing, privacy and telemetry.

## Troubleshooting

- **No confirmation e-mail**: the base URL is empty, Email isn't set up, the address has an opt-out of every purpose, or it passed the confirmation cap. The e-mail outbox retries what the e-mail service refused.
- **A member shows Not synced**: the provider refused the change; read the error on the member's page, fix it and use **Retry sync**.
- **Waiting for the provider**: the provider's feature is off or it is not set up. Changes wait without using attempts.
- **No welcome code**: members added by an admin, an import, a recipe or the provider are silent. The coupon must be a code coupon, not an automatic one.
- **An import row is refused**: the address left the list, bounced, or stopped all marketing. Only a new sign-up brings it back.
