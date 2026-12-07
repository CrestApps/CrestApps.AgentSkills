---
name: orchardcore-mailing-lists
description: Skill for the CrestApps Orchard Core Mailing Lists building block (CrestApps.OrchardCore.MailingLists) for newsletter sign-ups. Covers the Mailing Lists, Sign-up Widget, Mailchimp and Welcome Coupon features, MailingList and MailingListMember records, double opt-in, proof of consent, the list e-mails, unsubscribe links on the e-mail preferences page, the provider outbox and reconciliation, Mailchimp webhooks, configuration, admin pages, permissions, recipe and deployment steps, workflows, Outreach audiences, campaigns and broadcasts to a list, reports, imports and extension points. Use this skill when requests mention newsletters, mailing lists, sign-up forms, double opt-in, subscribers, Mailchimp audiences, welcome coupons or a custom e-mail marketing provider. Strong matches include IMailingListProvider, IMailingListMemberService, IMailingListMemberObserver, AddMailingListProvider, MailingListSubscribeRequest, MailingListsPermissions, MailchimpListSettings and MailingListWelcomeCoupon.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Mailing Lists

## Newsletter Sign-ups and Subscribers

You are an Orchard Core expert. Generate accurate setup, recipes and extension code for the CrestApps Mailing Lists module. Mailing Lists keeps lists and their members with the evidence of each person's consent, confirms sign-ups, sends the confirmation, welcome and claim e-mails, and keeps a list on the site (**Local**) or at an outside provider such as Mailchimp. It does not write or send newsletters: send a list with a Marketing campaign (whose body is edited with the shared `EmailHtmlEditor` shape, see `orchardcore-crestapps-resources`) or an Email Messaging Channel broadcast, or from the provider's own tools.

### Guidelines

- Install `CrestApps.OrchardCore.MailingLists` (and `CrestApps.OrchardCore.MailingLists.Mailchimp`, `CrestApps.OrchardCore.Checkout.MailingLists` when used), or `CrestApps.OrchardCore.Cms.Core.Targets`, in the web/startup project. Reference `CrestApps.OrchardCore.MailingLists.Abstractions` (namespace `CrestApps.OrchardCore.MailingLists`) for records, contracts and `MailingListsPermissions`.
- Lists, members and the provider outbox are catalog records in the `MailingLists` YesSql collection (`MailingListsConstants.CollectionName`), not content items.
- Every member change goes through `IMailingListMemberService`. Never write `MailingListMember` records directly: the service takes the member's lock, runs the observers, queues the provider outbox and records consent.
- Set the site's **Base URL** (**Settings > General**). Confirmation, claim and welcome e-mails build their links on it only, and none is sent without it.
- Mailing Lists knows nothing of commerce. The welcome coupon is the Checkout bridge feature **Mailing List Welcome Coupon**; with only one of Checkout or Mailing Lists on, no coupon option shows.
- Unsubscribe links open the shared e-mail preferences page of the **E-mail Preferences** feature (`orchardcore-email-preferences`). Mailing Lists has no unsubscribe page of its own.
- All recipe JSON must be wrapped in `{ "steps": [...] }`.
- All C# classes must use the `sealed` modifier, except View Models.

### Features

| Feature | ID | Depends on | Adds |
|---|---|---|---|
| Mailing Lists | `CrestApps.OrchardCore.MailingLists` | E-mail Preferences (`CrestApps.OrchardCore.Consent`), CrestApps Resources, `OrchardCore.Email` | Lists, members, sign-up, verification, e-mails, provider seam, admin pages, settings |
| Mailing List Sign-up Widget | `CrestApps.OrchardCore.MailingLists.SignupWidget` | Mailing Lists, `OrchardCore.Widgets`, `OrchardCore.RateLimits` | The `MailingListSignup` widget with `MailingListSignupPart` |
| Mailing Lists Mailchimp (Preview) | `CrestApps.OrchardCore.MailingLists.Mailchimp` | Mailing Lists, Provider Webhook Inbox (`CrestApps.OrchardCore.ContactCenter.ProviderInbox`), `OrchardCore.Secrets` | The `Mailchimp` provider, its settings card, list card and webhook |
| Mailing List Welcome Coupon (module **Checkout for Mailing Lists**, category Commerce) | `CrestApps.OrchardCore.Checkout.MailingLists` | Checkout (`CrestApps.OrchardCore.Checkout`), Mailing Lists | A **Welcome Coupon** card on the list editor and one code per new address |

Mailing Lists and the widget are in the **Communication** category. Integrations turn on with their feature: Timeline (member history), Workflows, Recipes and Deployment, CrestApps Recipes (step and activity schemas), Data Pipelines Core (the **Mailing lists** report data source), Content Transfer (member import), Marketing (campaigns to a list) and the Email Messaging Channel (bounces mark members **Cleaned**, broadcasts to a list).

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

## Model

`MailingList` is a `CatalogItem` managed by `IMailingListManager` (an `ICatalogManager<MailingList>` with `FindByNameAsync`), so `MailingListHandler` and every `IMailingListSettingsValidator` run for the editor and for recipes.

| Property | Default | Meaning |
|---|---|---|
| `Name` | | Technical name, unique: letters, digits, `-` and `_`, starting with a letter, 128 characters at most. Workflows and recipes find a list by it |
| `DisplayText`, `Description` | | Shown on the sign-up form, in the e-mails and on the e-mail preferences page |
| `ProviderName` | `Local` | Where the list lives (`MailingListsConstants.LocalProviderName`, `Mailchimp`, or your provider's `Name`) |
| `Confirmation` | `Email` | `None` (single opt-in), `Email` (double opt-in by the site), `Provider` (the provider's own confirmation e-mail) |
| `SkipConfirmationForVerifiedUsers` | `true` | A signed-in user whose confirmed account e-mail is the address is subscribed and verified at once |
| `ConfirmationLinkLifetime` | 7 days | One hour to 30 days (the editor sets whole days) |
| `ConsentText`, `ConsentTextVersion` | | The text shown on the form; the version goes up each time the wording changes (`MailingListConsentTextMarker`) |
| `ShowOnPreferencesPage` | `false` | Offers the list to everyone on the e-mail preferences page |
| `SendWelcomeEmail` | `true` | A welcome offer is e-mailed even when this is off |
| `IsEnabled` | `true` | Off: not offered by widgets, workflows or campaigns; admins can still add and import, members can still leave |
| `Properties` | | Settings other features keep: `MailingListWelcomeCoupon`, `MailchimpListSettings`, `MailingListReconciliationState`, `MailingListProviderMarker`, `MailingListConsentTextMarker` |

`MailingListMember` is one address on one list (`MailingListMemberIndex`): `ListId`, `Contact` (`ContactInfo` with `Email` and `Name`), `NormalizedEmail` (`EmailAddresses.Normalize`), `Status`, `EmailVerifiedUtc`, `VerificationNonce`, `Source` and `SourceId` (`MailingListMemberSources`: `Widget`, `Admin`, `Import`, `Api`, `Workflow`, `Provider`, ...), `SourceName` (where the person first signed up, such as `footer`, 64 characters), `UserId`, `Consent` (`MailingListConsentEvidence`), `SubscribedUtc`, `UnsubscribedUtc`, `UnsubscribeReason`, `StatusChangedUtc`, `ProviderMemberId`, `SyncState` (`Synced`, `Pending`, `Failed`), `SyncError`, `Fields` (profile fields such as `WelcomeCode`), `Tags` (at most 50) and `Properties`.

| Status (`MailingListMemberStatus`) | May move to |
|---|---|
| `Pending` | `Subscribed`, `Unsubscribed`, `Cleaned` |
| `Subscribed` | `Unsubscribed`, `Cleaned` |
| `Unsubscribed` | `Pending` (a new sign-up), `Subscribed` (a sign-up the account proved, or the provider's change) |
| `Cleaned` (mail bounces) | `Pending` only, so the address confirms again |

Deleting a list keeps its members until they are erased. Unconfirmed sign-ups are deleted after `PendingRetentionDays` by the daily **Data retention** task (`PendingMembersRetentionPolicy`); one that had left the list goes back to `Unsubscribed` instead.

## Signing Up and Confirming

`IMailingListMemberService.SubscribeAsync(MailingListSubscribeRequest)` signs an address up to one list. It refuses a missing or disabled list (unless `Silent`), an invalid address (`EmailAddresses.IsValid`) and an address with an opt-out of every purpose on the `Email` channel, then picks the state:

- A request with `Status` (admin additions, imports) gets that state and no e-mail, but never brings back an address that left the list.
- A signed-in user with `EmailVerifiedByAccount` on a list with `SkipConfirmationForVerifiedUsers`: `Subscribed` and verified.
- `None`: `Subscribed`, except an address with a `Marketing` opt-out on file, which confirms first. `Provider` with a provider that has `ConfirmsAddresses`: `Pending`, the provider e-mails. Otherwise `Email`: `Pending` with a new nonce and the confirmation e-mail.
- A `Cleaned` address always confirms by e-mail. So does a new sign-up of an address that left the list, also on a `None` list, unless the signed-in person's confirmed account proves it (`SkipConfirmationForVerifiedUsers`).
- At most `ConfirmationCap` confirmation and claim e-mails per list and address in `ConfirmationCapMinutes` (aliases share the cap).

The result's `Outcome` is `Subscribed`, `ConfirmationSent`, `AlreadySubscribed` or `Refused`. Show the same message in every case so a form never reveals who is on a list. `Silent = true` sends no e-mail and gives no welcome offer.

**Verification links.** A confirmation or claim link opens `mailing-lists/verify?token=…` (route `MailingListVerify`; the old `mailing-lists/verify/{token}` form still works). The token is signed with `SignedTokenService` for the purpose `MailingListsConstants.VerifyTokenPurpose` (`CrestApps.MailingLists.Verify`) and holds the member id, the nonce and the link's end. Opening it changes nothing: the themed `MailingListVerify` page has a **Confirm** button whose `POST` verifies, so mail scanners never subscribe anyone. An expired or replaced link offers **Send Me a New Link** (`POST mailing-lists/verify/resend?token=…`, route `MailingListVerifyResend`). Verifying sets `EmailVerifiedUtc`, moves `Pending` to `Subscribed` and records a `Marketing` opt-in for the address.

**E-mails.** Three templated e-mail kinds in the `MailingLists` group go through the durable `ITemplatedEmailOutbox`:

| Kind (`MailingListsConstants.EmailKinds`) | Name in the editor | Sent when |
|---|---|---|
| `mailing-list-confirm` | Confirm a Sign-Up | A sign-up must confirm |
| `mailing-list-welcome` | Welcome | A person is subscribed and the list sends a welcome e-mail, or an observer gave a welcome offer |
| `mailing-list-claim` | Confirm the Address of a Subscriber | A single opt-in list and an observer holds an offer until the address is verified (`RequestsVerification`) |

Rewrite them under **Settings > Mailing Lists** (`MailingListEmailSettings`, the shared templated e-mail editor of `orchardcore-crestapps-resources`). Templates read `{{ Content }}`, `{{ Subject }}`, `{{ SiteName }}`, `{{ List.Name }}`, `{{ List.Description }}`, `{{ Member.Name }}`, `{{ Member.Email }}`, `{{ Links.Verify }}`, `{{ Links.Unsubscribe }}`, `{{ Values.Name }}` (such as `{{ Values.WelcomeCode }}`) and `{{ Blocks }}`. Keep `{{ Links.Unsubscribe }}` in every template.

## Unsubscribing, Consent and E-mail Preferences

- Every e-mail the module sends carries an `IUnsubscribeLinks` link with the scope `MailingList:{listId}` (`MailingListsConstants.UnsubscribeScopeKind`). `MailingListUnsubscribeScopeHandler` names the list on the e-mail preferences page and unsubscribes only that list; the page also offers **Stop All Marketing E-mail**.
- An `Email` opt-out with the `Marketing` purpose or no purpose recorded through `IConsentService.RecordAsync` unsubscribes the address from **every** list and each list's provider (`MailingListConsentSource`, which reports no opt-outs itself and ignores its own source `mailing-lists`). The page's **Stop All Marketing E-mail**, an old Marketing unsubscribe link, a customer unticking **Send me news and offers** and an admin unticking **Accepts marketing** all do it. A CRM contact's **Do not email** is set on the contact directly and does not.
- A sign-up asks consent with an empty purpose, so only an opt-out of every purpose refuses it. A person who stopped all marketing can join again; confirming records `ConsentChange { OptedOut = false, Purpose = Marketing, Source = "mailing-lists" }`, which also sets **Accepts marketing** on customers at the address. A provider's confirmation records no opt-in.
- `MailingListEmailPreferenceSource` lists, under **Your Subscriptions**, every list the address is on plus the enabled lists with `ShowOnPreferencesPage`; switching one on signs up as the list says (double opt-in sends a confirmation first).
- With the Email Messaging Channel on, an address the suppression list takes is marked **Cleaned** on every list (`MailingListSuppressionObserver`, an `IEmailSuppressionObserver`, through `IMailingListMemberService.CleanAsync`) and each provider is sent an unsubscribe.
- `EraseAsync(email)` deletes every membership, the member's stored e-mails, and queues `Erase` to each provider (permanent at Mailchimp). The address's opt-outs are kept.

## Admin Menu and Permissions

| Menu or page | Route (under the admin prefix) | Permission |
|---|---|---|
| **Mailing Lists > Lists** | `mailing-lists` | `ViewMailingListMembers` |
| **Add Mailing List**, **Edit** | `mailing-lists/create`, `mailing-lists/edit/{id}` | `ManageMailingLists` |
| A list's members (bulk **Unsubscribe**, **Send a new confirmation link**, **Retry sync**, **Erase (privacy request)**) | `mailing-lists/{listId}/members` | `ViewMailingListMembers`; bulk actions `ManageMailingListMembers` |
| A member's page, **Download Proof of Consent** | `mailing-lists/{listId}/members/{id}`, `.../proof-of-consent` | `ViewMailingListMembers` |
| **Add Member** | `mailing-lists/{listId}/add-member` | `ManageMailingListMembers` |
| **Settings > Mailing Lists** (e-mail templates, **Proof of Consent**, the **Mailchimp** card) | Site settings group `mailing-lists` | `ManageMailingListSettings` |

| Permission | Name | Implied by |
|---|---|---|
| `ManageMailingLists` | Manage mailing lists | |
| `ManageMailingListMembers` | Manage the members of mailing lists | `ManageMailingLists` |
| `ViewMailingListMembers` | View the members of mailing lists | `ManageMailingListMembers` |
| `ManageMailingListSettings` | Manage the mailing lists settings | |

The Administrator role holds all four. **Add Member** subscribes at once (`Source = Admin`, silent) and requires **Where the person agreed**; the admin is kept as `AddedByUserId`. **Settings > Mailing Lists > Proof of Consent** (`MailingListConsentSettings.RemoteAddressMode`) keeps sign-up and confirmation addresses **Hashed** (default), **Encrypted**, **Plain text** or **Disabled**; a change converts existing members in the background (resumable step `MailingLists.ConsentAddresses`). Lists and members render through Orchard Core's `AdminList`; the editor is `IDisplayManager<MailingList>`, so features add cards with a `DisplayDriver<MailingList>`.

## Sign-up Widget

The **Mailing List Sign-up** widget (`MailingListSignup` type, `MailingListSignupPart`: `ListIds`, `Heading`, `Text`, `ButtonLabel`, `AskForName`, `SourceName`, `SuccessMessage`) posts to `POST mailing-lists/subscribe/{widgetId}` (route `MailingListSubscribe`). It answers only for a published widget the visitor may view, uses a hidden trap field (`PublicFormTrap`), Orchard Core's ReCaptcha when its keys are set, and the `MailingListSignup` rate limit group (10 sign-ups in 10 minutes per user or client address). One list is joined at once; several are offered as checkboxes. A post may carry `source` when the widget names no **Sign-up place**.

## Configuration

`MailingListsOptions` reads `OrchardCore:CrestApps:MailingLists` from the host, or `CrestApps:MailingLists` in a tenant's own `appsettings.json`.

```json
{
  "OrchardCore": {
    "CrestApps": {
      "MailingLists": {
        "SyncBatchSize": 25,
        "SyncMaxAttempts": 8,
        "PendingRetentionDays": 30,
        "ConfirmationCap": 3,
        "ConfirmationCapMinutes": 15
      }
    }
  }
}
```

| Setting | Default | Meaning |
|---|---|---|
| `SyncBatchSize` | 25 | Member changes the provider outbox sends per batch |
| `SyncMaxAttempts` | 8 | Tries before a member is marked **Not synced** |
| `PendingRetentionDays` | 30 | Days an unconfirmed sign-up is kept (1 at least) |
| `ConfirmationCap` | 3 | Confirmation and claim e-mails per list and address in the window; 0 turns the cap off |
| `ConfirmationCapMinutes` | 15 | The cap's window |

Environment variables: `OrchardCore__CrestApps__MailingLists__PendingRetentionDays=14`, or per tenant `OrchardCore__Default__CrestApps__MailingLists__ConfirmationCap=5`. The Mailchimp connection is a site setting, not configuration.

## Providers and Mailchimp

A list's provider decides where it lives; the site always keeps every member and the evidence of consent. `IMailingListProviderResolver.Resolve(list)` falls back to Local when the named provider's feature is off (the list shows **Provider not available**), but the outbox never does: changes wait.

- Each member change on a non-local list is queued as a `MailingListSyncItem` (`Upsert`, `Unsubscribe`, `Erase`) on the leased work queue in the same unit of work, sent after the commit, and retried by **Send mailing list changes to providers** (every minute) with back-off from 1 minute to 6 hours. A provider whose feature is off or `IsConfiguredAsync` is false makes changes wait without using attempts (**Waiting for the provider**).
- **Reconcile mailing lists with providers** (daily, `40 3 * * *`) reads `GetChangesAsync` for providers with `ReportsChanges`, up to 200 pages a list, and applies them through `ApplyProviderChangeAsync`, which ignores a change older than the member's `StatusChangedUtc`.
- A list that moves to another provider or audience sends its members there in the background (resumable step `MailingLists.ProviderResync`, `IMailingListProvider.GetDestination`).

Mailchimp setup: save the API key as a text secret (for example `Mailchimp.ApiKey`, see `orchardcore-secrets`), choose it in **Settings > Mailing Lists > Mailchimp** (`MailchimpSettings.SecretName`, `ServerPrefix`), click **Test the Connection**, then set a list's **Where the list lives** to **Mailchimp**, fill its **Mailchimp** card (`MailchimpListSettings`) and click **Register the Webhook**. Webhooks arrive at `mailing-lists/mailchimp/webhooks/{listId}/{secret}` and go through the provider webhook inbox. The provider contract, a custom provider, the Mailchimp push and webhook details are in [providers and Mailchimp](references/providers-and-mailchimp.md).

## Welcome Coupon

With Checkout and the **Mailing List Welcome Coupon** feature on, the list editor's **Welcome Coupon** card (`MailingListWelcomeCoupon` in the list's properties: `IsEnabled`, `CouponId`, `CouponCode`, `Prefix` `WELCOME-`, `ValidForDays` 30, `Timing` `AtSignup` or `AfterVerification`, `Delivery` `Email` or `Provider`) gives each new address one code of a Checkout code coupon through `ICouponIssuer`, once per list and address ever. Members an admin, an import, a recipe or the provider added never get one. See [welcome offers](references/welcome-offers.md) for the rules, profile fields and writing your own offer.

## Recipes and Deployment

| Step | Matched by | Notes |
|---|---|---|
| `MailingLists` (entries `MailingLists`) | `ItemId` | Through the list manager, so list rules and validators run |
| `MailingListMembers` (entries `Members`) | `ItemId`, then list and address | Sends no e-mail, gives no offer, pushes nothing; never re-subscribes an address that left the list |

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
          "SkipConfirmationForVerifiedUsers": true,
          "ConfirmationLinkLifetime": "7.00:00:00",
          "ConsentText": "Yes, send me the weekly news. I can unsubscribe at any time.",
          "ShowOnPreferencesPage": true,
          "SendWelcomeEmail": true,
          "IsEnabled": true
        }
      ]
    }
  ]
}
```

Deployment steps **Mailing lists** and **Mailing list members** (category Mailing Lists). Members are personal data: the members step is in a plan only when someone adds it. E-mail templates and consent settings travel with the `Settings` step. Members, Mailchimp and welcome coupon recipes are in [recipes and integrations](references/recipes-and-integrations.md).

## Workflows, Outreach and Other Integrations

| Area | What it adds |
|---|---|
| Workflows (category **Mailing Lists**) | Events **Mailing List Member Subscribed**, **Mailing List Member Verified**, **Mailing List Member Unsubscribed** (input `ListId`, `ListName`, `MemberId`, `Email`, `Name`, `Status`, `Source`, `SourceName`); tasks **Subscribe to Mailing List** (`List`, `Email`, `PersonName`, `SourceName`, Liquid) and **Unsubscribe from Mailing List** (`List` empty for every list, `Email`), outcomes `Done` and `Failed` |
| Outreach | Audience source `MailingList` (`MailingListAudienceSource`, run property `MailingListId`), recipient policy `MailingListMembershipRecipientPolicy`, audience provider `MailingList` (`MailingListOutreachAudienceProvider`) |
| Marketing | A campaign's **Send to** a mailing list (`Campaign.AudienceKind` `MailingList`, `Campaign.MailingListId`); its links unsubscribe the list (`orchardcore-marketing`) |
| Email Messaging Channel | Broadcasts **Send to** a list (`MessagingBroadcast.AudienceProvider`, `AudienceId`); bulk mail needs an address that can add `List-Unsubscribe` (`orchardcore-omnichannel-messaging`) |
| Data Pipelines Core | Data source **Mailing lists** (`MailingLists`) with data set **Mailing list members** (`MailingListMembers`), read with `ViewMailingListMembers` |
| Content Transfer | Import target `MailingLists.MailingListMember` (columns `List`, `Email`, `Name`, `Status`, `Source`, `Tags`) |
| Personal data | `MailingListPersonalDataContributor` exports and erases memberships |
| Telemetry | Meter `CrestApps.OrchardCore.MailingLists`: `crestapps.mailing_lists.sign_ups`, `.verifications`, `.unsubscribes`, `.sync_failures` |

Sending to a list in a campaign or broadcast needs **Manage mailing lists** (`IOutreachAudienceProvider.CanSendAsync`). Mailing Lists registers no AI tools and no outgoing webhook events; the only webhook is Mailchimp's incoming one.

## Extension Points

| Contract | Register with | For |
|---|---|---|
| `IMailingListProvider` (+ optional `IMailingListBatchProvider`, `IMailingListProfileFieldMapping`) | `services.AddMailingListProvider<T>()` | A place a list lives |
| `IMailingListMemberObserver` or `MailingListMemberObserverBase` | `services.AddMailingListMemberObserver<T>()` | `SignedUpAsync`, `SubscribedAsync`, `VerifiedAsync`, `UnsubscribedAsync`, `ErasedAsync`; runs in the member service's unit of work and must not commit |
| `IMailingListSettingsValidator` | `services.TryAddEnumerable(ServiceDescriptor.Scoped<IMailingListSettingsValidator, T>())` | Checking settings your feature keeps in a list's `Properties` (editor and recipes) |
| `IMailingListProfileFieldProvider` | `services.TryAddEnumerable(ServiceDescriptor.Scoped<IMailingListProfileFieldProvider, T>())` | Naming fields you write to `MailingListMember.Fields` |
| `IMailingListMemberService` | provided | `SubscribeAsync`, `VerifyAsync`, `ResendConfirmationAsync`, `UnsubscribeAsync`, `CleanAsync`, `ApplyProviderChangeAsync`, `RetrySyncAsync`, `EraseAsync` |
| `IMailingListManager`, `IMailingListProviderResolver` | provided | Lists by id or name; providers, `Resolve(list)`, `MailingList.IsLocal()` |

### Sign People Up From Your Own Form

```csharp
using CrestApps.OrchardCore.MailingLists.Models;
using CrestApps.OrchardCore.MailingLists.Services;

namespace MyCompany.OrchardCore.Registration;

public sealed class NewsletterOptIn
{
    private readonly IMailingListManager _lists;
    private readonly IMailingListMemberService _members;

    public NewsletterOptIn(IMailingListManager lists, IMailingListMemberService members)
    {
        _lists = lists;
        _members = members;
    }

    public async Task<bool> SignUpAsync(string email, string name, string userId, bool emailConfirmed, string userAgent, CancellationToken cancellationToken = default)
    {
        var list = await _lists.FindByNameAsync("weekly-news", cancellationToken);

        if (list is null)
        {
            return false;
        }

        // The list decides double or single opt-in; the service sends the confirmation e-mail after the commit.
        var result = await _members.SubscribeAsync(new MailingListSubscribeRequest
        {
            ListId = list.ItemId,
            Email = email,
            Name = name,
            UserId = userId,
            EmailVerifiedByAccount = emailConfirmed,
            Source = MailingListMemberSources.Api,
            SourceName = "registration",
            ConsentForm = "/account/register",
            UserAgent = userAgent,
        }, cancellationToken);

        // Show one message whatever the outcome, so the form never reveals who is subscribed.
        return result.Succeeded;
    }
}
```

Register it with `services.AddScoped<NewsletterOptIn>();` in a startup of a feature that depends on `MailingListsConstants.Features.MailingLists`.

## Troubleshooting

| Symptom | Check |
|---|---|
| No confirmation or welcome e-mail | Set **Base URL** (the Mailing Lists pages warn until it is set) and configure Orchard Core Email |
| Widget says *This form isn't set up yet.* | None of its lists is enabled (**Offer the list to people**) |
| A person can't be added back by an admin or import | The address left the list; only a new sign-up brings it back |
| List shows **Provider not available** | The provider's feature is off; changes wait in the outbox |
| Members marked **Not synced** | Read the member's sync error, fix the connection, use **Retry sync** |
| Mailchimp changes don't come back | Register the webhook again (also after moving the list to another site); the daily reconciliation catches up |
| No coupon option on the list | Turn on **Mailing List Welcome Coupon** (needs Checkout) |

Related skills: `orchardcore-email-preferences`, `orchardcore-marketing`, `orchardcore-checkout`, `orchardcore-outreach`, `orchardcore-omnichannel-messaging`, `orchardcore-webhooks`, `orchardcore-crestapps-recipes`, `orchardcore-crestapps-resources`, `orchardcore-secrets`, `orchardcore-workflows`.
