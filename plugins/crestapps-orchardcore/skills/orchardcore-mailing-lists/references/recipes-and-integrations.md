# Mailing Lists Recipes and Integrations

## Recipe Steps

Schemas for both steps register with CrestApps Recipes (`MailingListsRecipeStepSchema`, `MailingListMembersRecipeStepSchema`). Import lists before their members.

### `MailingLists`

Entries under `MailingLists`, matched by `ItemId`, created or updated through the list manager so `MailingListHandler` and every `IMailingListSettingsValidator` run. `Name` and `DisplayText` are required; `Confirmation` is `None`, `Email` or `Provider`; `ConfirmationLinkLifetime` is a time span (`7.00:00:00`). `Properties` carries what other features keep on the list (`MailingListWelcomeCoupon`, `MailchimpListSettings`); a changed consent text raises `ConsentTextVersion`, and a list deployed from another site keeps the version it came with.

```json
{
  "steps": [
    {
      "name": "MailingLists",
      "MailingLists": [
        {
          "ItemId": "4ml00000000000000000000002",
          "Name": "store-news",
          "DisplayText": "Store news",
          "Description": "New products and offers, twice a month.",
          "ProviderName": "Mailchimp",
          "Confirmation": "Provider",
          "ConsentText": "Yes, send me store news. I can unsubscribe at any time.",
          "IsEnabled": true,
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

Leave the Mailchimp webhook properties out of hand-written recipes: the secrets are protected with the source site's keys. Register the webhook again on the target.

### `MailingListMembers`

Entries under `Members`, matched by `ItemId`, then by list and address. `ListId` and `Contact.Email` are required. The step writes members with their evidence of consent; it sends no e-mail, gives no welcome offer and pushes nothing to a provider. A member that left the list on the site (`Unsubscribed`, `Cleaned`, or `Pending` again after leaving) is kept as it is when the step would make it `Pending` or `Subscribed`.

```json
{
  "steps": [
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
          "SubscribedUtc": "2026-11-02T09:30:00Z",
          "EmailVerifiedUtc": "2026-11-02T09:30:00Z",
          "Consent": {
            "Text": "Yes, send me the weekly news. I can unsubscribe at any time.",
            "Form": "Signed up on paper at the trade fair",
            "AgreedUtc": "2026-11-02T09:28:00Z"
          }
        }
      ]
    }
  ]
}
```

### Deployment

| Deployment step | Category | Exports |
|---|---|---|
| **Mailing lists** (`MailingListsDeploymentStep`) | Mailing Lists | Every list with its settings, without members |
| **Mailing list members** (`MailingListMembersDeploymentStep`) | Mailing Lists | Members (personal data: only when someone adds the step to a plan) |
| **Mailing list e-mail templates**, **Mailing list consent settings**, **Mailchimp settings** | - | One settings section each, for the `Settings` step. Mailchimp's names the secret and never holds the key |

The e-mail templates (`MailingListEmailSettings`: `Layout`, `Templates` by kind, each `IsEnabled`, `Subject`, `Body`), the proof-of-consent mode (`MailingListConsentSettings`) and `MailchimpSettings` travel with the `Settings` step. A `Settings` step that sets `MailingListConsentSettings` starts the background conversion of members' stored addresses (`MailingListConsentSettingsRecipeEvents`). A hash or a cipher belongs to the tenant that made it.

## Workflows

With `OrchardCore.Workflows`, category **Mailing Lists**:

| Activity | Kind | Notes |
|---|---|---|
| **Mailing List Member Subscribed** (`MailingListMemberSubscribedEvent`) | Event | A member became subscribed |
| **Mailing List Member Verified** (`MailingListMemberVerifiedEvent`) | Event | A member's address was verified |
| **Mailing List Member Unsubscribed** (`MailingListMemberUnsubscribedEvent`) | Event | A member was unsubscribed or cleaned |
| **Subscribe to Mailing List** (`SubscribeToMailingListTask`) | Task | `List` (id or technical name), `Email`, `PersonName`, `SourceName`, all Liquid. Signs up as the list says (a confirmation e-mail on a double opt-in list). Outcomes `Done`, `Failed` |
| **Unsubscribe from Mailing List** (`UnsubscribeFromMailingListTask`) | Task | `List` (empty for every list), `Email`. Outcomes `Done`, `Failed` |

Events start after the request commits, with `ListId`, `ListName`, `MemberId`, `Email`, `Name`, `Status`, `Source` and `SourceName` in the input. With the Subscribe task, any Orchard Core Forms form can sign people up: set **E-mail** to `{{ Request.Form.email }}` and the list to its technical name.

## Outreach, Marketing and Broadcasts

- **Audience source** `MailingList` (`MailingListAudienceSource`, `MailingListsConstants.OutreachAudienceSource`): the subscribed members of one list, a page at a time, as the list is when each batch goes out. A run names the list in its `MailingListId` property (`MailingListsConstants.OutreachListIdProperty`), or with `OwnerType = "MailingList"` and the list id as `OwnerId`.
- **Recipient policy** `MailingListMembershipRecipientPolicy` skips a recipient who left the list after the page was read or while the e-mail waited for the sending address.
- **Audience provider** `MailingList` (`MailingListOutreachAudienceProvider`, `IOutreachAudienceProvider`) configures a run for a list: `AudienceSource`, the list id, `ConsentChannel = Email`, `ConsentPurpose = Marketing`, and the run properties `OutreachConstants.UnsubscribeScopeKindProperty` (`MailingList`) and `UnsubscribeScopeIdProperty` (the list id), so each e-mail's link leaves only that list. Only enabled lists are offered, and only to people with **Manage mailing lists** (`CanSendAsync`).
- **Marketing**: the campaign editor's **Audience** card shows **Send to** (**The customers of a segment** or **The members of a mailing list**). The campaign keeps `AudienceKind` (`Segment` or `MailingList`) and `MailingListId`; the Liquid has `{{ Recipient.Name }}` and `{{ Recipient.Email }}`. The `MarketingCampaigns` recipe step carries both fields and imports a list campaign only while Mailing Lists is on.
- **Email Messaging Channel broadcasts**: **Send to** lists the enabled lists next to **The recipients picked below** (`MessagingBroadcast.AudienceProvider`, `AudienceId`, also in the `MessagingBroadcasts` step). A broadcast to a list is bulk mail, refused from an address that can't add the one-click `List-Unsubscribe` header.

```json
{
  "steps": [
    {
      "name": "MarketingCampaigns",
      "Campaigns": [
        {
          "ItemId": "4cp00000000000000000000009",
          "Name": "November newsletter",
          "AudienceKind": "MailingList",
          "MailingListId": "4ml00000000000000000000001",
          "SenderAddress": "news@contoso.com",
          "Subject": "What's new in November",
          "Body": "<p>Hi {{ Recipient.Name | default: \"there\" }},</p><p>Here is our news.</p>"
        }
      ]
    }
  ]
}
```

## Reports and Imports

With `OrchardCore.DataPipelines.Core`, the data source **Mailing lists** (`MailingLists`, `MailingListsReportDataSource`) has the data set **Mailing list members** (`MailingListMembers`, one row per member, read with `ViewMailingListMembers`): `ItemId`, `ListId`, `List`, `Email`, `Name`, `Status`, `Source`, `SourceName`, `IsVerified`, `SyncState`, `UserId`, and the dates `SignedUpUtc` (main date), `SubscribedUtc`, `UnsubscribedUtc`, `EmailVerifiedUtc`, `StatusChangedUtc`. Client addresses, nonces and provider errors are never exposed.

With Content Transfer, **Mailing list members** is an import target (`MailingLists.MailingListMember`, `/Admin/import/contents/MailingLists.MailingListMember`) for people with **Manage the members of mailing lists**:

| Column | Also read from | Holds |
|---|---|---|
| `List` | `ListId`, `ListName`, `MailingList` | Technical name or id |
| `Email` | `EmailAddress`, `E-mail` | The address |
| `Name` | `FullName` | Optional |
| `Status` | | `Subscribed` (default) or `Pending` |
| `Source` | `SourceName`, `SignUpPlace` | Where the person signed up, optional |
| `Tags` | | Comma or semicolon separated, optional |

Each row is a silent import (`Source = Import`, the uploader kept as `AddedByUserId`). It never subscribes an address that is `Unsubscribed` or `Cleaned` on the list, `Pending` again after leaving, or that stopped all marketing e-mail.

## Unsubscribing, Consent and E-mail Preferences

- Every e-mail the module sends carries an `IUnsubscribeLinks` link with the scope `MailingList:{listId}` (`MailingListsConstants.UnsubscribeScopeKind`). `MailingListUnsubscribeScopeHandler` names the list on the e-mail preferences page and unsubscribes only that list; the page also offers **Stop all marketing e-mail**.
- An `Email` opt-out with the `Marketing` purpose or no purpose recorded through `IConsentService.RecordAsync` unsubscribes the address from **every** list and each list's provider (`MailingListConsentSource`, which reports no opt-outs itself and ignores its own source `mailing-lists`). The page's **Stop all marketing e-mail**, an old Marketing unsubscribe link, a customer unticking **Send me news and offers** and an admin unticking **Accepts marketing** all do it. A CRM contact's **Do not email** is set on the contact directly and does not.
- A sign-up asks consent with an empty purpose, so only an opt-out of every purpose refuses it. A person who stopped all marketing can join again; confirming records `ConsentChange { OptedOut = false, Purpose = Marketing, Source = "mailing-lists" }`, which also sets **Accepts marketing** on customers at the address. A provider's confirmation records no opt-in.
- `MailingListEmailPreferenceSource` lists, under **Your subscriptions**, every list the address is on plus the enabled lists with `ShowOnPreferencesPage`; switching one on signs up as the list says (double opt-in sends a confirmation first).
- With the Email Messaging Channel on, an address the suppression list takes is marked **Cleaned** on every list (`MailingListSuppressionObserver`, an `IEmailSuppressionObserver`, through `IMailingListMemberService.CleanAsync`) and each provider is sent an unsubscribe.
- `EraseAsync(email)` deletes every membership, the member's stored e-mails, and queues `Erase` to each provider (permanent at Mailchimp). The address's opt-outs are kept.

## Privacy and Retention

- `MailingListPersonalDataContributor` exports memberships found by the person's addresses or user id, with the evidence (a hashed address shows as `Hashed`), and erases them through `EraseAsync`.
- **Download proof of consent** on a member's page gives one JSON file with the membership, the evidence and, with Timeline on, the member's history.
- `PendingMembersRetentionPolicy` deletes members still `Pending` after `PendingRetentionDays`.
- Each mailing list e-mail's source is the member (`RecordRef("MailingListMember", memberId)`), so an erasure deletes the stored e-mails too.

## Telemetry

Meter `CrestApps.OrchardCore.MailingLists` (`MailingListsTelemetry`), with no address, member id or list id on a metric:

| Instrument | Tags |
|---|---|
| `crestapps.mailing_lists.sign_ups` | `outcome`, `source` |
| `crestapps.mailing_lists.verifications` | |
| `crestapps.mailing_lists.unsubscribes` | `source` |
| `crestapps.mailing_lists.sync_failures` | `provider`, `retry` |
