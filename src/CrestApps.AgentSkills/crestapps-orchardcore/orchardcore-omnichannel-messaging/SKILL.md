---
name: orchardcore-omnichannel-messaging
description: Skill for the CrestApps Omnichannel Messaging Workspace in Orchard Core, a human-operated inbox for every non-voice channel, with its SMS and Email Messaging Channels and AI email automation. Covers the Messaging, Messaging.Sms, Messaging.Email, Omnichannel.Email, RoutedDistribution and Azure features, SMS numbers and keywords, MMS pictures, email addresses sending over SMTP or Orchard Core email, inbound email webhooks and IMAP, sending limits, bounces and the suppression list, AI email campaigns and AI agent entry points, routing rules, AI handoff, templates, broadcasts, the messaging recipe steps and permissions, and building a channel with IMessagingChannel. Use this skill when requests mention the messaging workspace, two-way SMS or email for agents, the email channel, email automation, messaging routing rules, or adding a channel to the inbox. Strong matches include IMessagingChannel, IEmailTransport, IEmailInboundReceiver, IAutomatedMessagingChannel, MessagingRoutingRule, and MessagingConstants.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core Omnichannel Messaging Workspace

## Configure the Messaging Workspace

You are an Orchard Core expert. Set up the human messaging inbox, its SMS and
email channels, routing and permissions, and extend it with new channels
through its contracts instead of changing the workspace.

### Guidelines

- Install `CrestApps.OrchardCore.Omnichannel.Messaging` and the channel
  packages (`CrestApps.OrchardCore.Omnichannel.Messaging.Sms`,
  `CrestApps.OrchardCore.Omnichannel.Messaging.Email`,
  `CrestApps.OrchardCore.Omnichannel.Email`) in the web/startup project.
- The workspace carries no channel. Enable a channel feature; enabling **SMS
  Messaging Channel** or **Email Messaging Channel** enables the workspace and
  everything it needs.
- It does not need Contact Center Voice or the Omnichannel Management CRM
  screens; addresses come from the dependency-only Omnichannel Channel
  Endpoints feature.
- Where an address's messages go (queue, agent or AI agent, hours,
  auto-replies) is set on its **Text messages** or **Email** inbound entry
  point, covered by `orchardcore-contact-center`. Conversations nobody owns are
  assigned by routing rules.
- The workspace is the human counterpart to `orchardcore-omnichannel-sms` and
  to Email Omnichannel Automation; both run on the same addresses and an
  automated conversation hands off into it.
- Keep provider secrets in Orchard Core SMS or email settings, the address's
  protected password fields or configuration, never in recipes or source. C#
  samples use `sealed` classes.

## Features

| Feature | ID | Depends on |
|---|---|---|
| Omnichannel Messaging Workspace | `CrestApps.OrchardCore.Omnichannel.Messaging` | `CrestApps.OrchardCore.Omnichannel.ChannelEndpoints`, `CrestApps.OrchardCore.ContactCenter.AgentServices`, `CrestApps.OrchardCore.ContactCenter.EntryPoints`, `OrchardCore.SignalR`, `CrestApps.OrchardCore.Teams` (routing rules pick through it), `CrestApps.OrchardCore.Outreach` (sends broadcasts) |
| SMS Messaging Channel | `CrestApps.OrchardCore.Omnichannel.Messaging.Sms` | the workspace, `CrestApps.OrchardCore.ContactCenter.ProviderInbox` (the **Provider Webhook Inbox** of the Webhooks module), `OrchardCore.Sms` |
| Email Messaging Channel | `CrestApps.OrchardCore.Omnichannel.Messaging.Email` | the workspace, `CrestApps.OrchardCore.ContactCenter.ProviderInbox`, E-mail Preferences (`CrestApps.OrchardCore.Consent`, its unsubscribe page; see `orchardcore-consent`), `OrchardCore.Email` |
| Email Omnichannel Automation | `CrestApps.OrchardCore.Omnichannel.Email` | `CrestApps.OrchardCore.AI`, `CrestApps.OrchardCore.AI.Chat.Core`, `CrestApps.OrchardCore.Omnichannel.Managements`, the Email Messaging Channel, `CrestApps.OrchardCore.ContactCenter.BusinessHours` |
| Omnichannel Messaging Routed Distribution | `CrestApps.OrchardCore.Omnichannel.Messaging.RoutedDistribution` | the workspace, `CrestApps.OrchardCore.ContactCenter.Queues` |
| Omnichannel Messaging - Azure Blob Storage | `CrestApps.OrchardCore.Omnichannel.Messaging.Azure` | the workspace. Keeps pictures in Azure Blob Storage (see Pictures below) |

All are in the **Contact Center** category. Admin menus: **Messaging >
Inbox**, **Messaging > Broadcasts**, **Messaging > Templates**, **Messaging >
Routing rules**, and (email) **Interaction center > Management > Email
suppressions** plus the **Inbound email** tab of **Settings > Communication >
Email**.

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.Omnichannel.Messaging.Sms",
        "CrestApps.OrchardCore.Omnichannel.Messaging.Email",
        "CrestApps.OrchardCore.Omnichannel.Messaging.RoutedDistribution"
      ],
      "disable": []
    }
  ]
}
```

Operators are Contact Center agent profiles; a bare profile is created the
first time a permitted user opens the inbox, which is what ties them to their
queues.

## Set Up SMS

1. Configure an SMS provider (Twilio, Azure from `orchardcore-sms-azure`, or
   Telnyx from `orchardcore-telephony-telnyx`) and the tenant default at
   **Settings > Communication > SMS**.
2. Add each number at **Interaction center > Management > Omnichannel
   addresses** with **Text messages (SMS)** ticked. The SMS settings pick the
   **Provider** that owns the number (empty uses the default) and the **Agents
   who text from this number**.
3. Add a **Text messages** entry point under **Interaction center > Management
   > Inbound entry points**: route to an agent or a queue, choose **Shared
   pool** or **Routed** distribution, and set the auto-reply (at most once a
   day per conversation) and closed auto-reply.
4. Grant the permissions below.
5. Point the provider webhook at the site: Twilio `api/twilio/webhook/sms`
   (mapped by this channel, shown as **Webhook URL** on the Twilio tab), Telnyx
   `api/telnyx/webhook/sms`, ACS through `api/azure/webhook/eventgrid`
   (`orchardcore-omnichannel-event-grid`).
6. Open **Messaging > Inbox**.

Inbound deliveries are committed to the durable provider webhook inbox (keyed on
the provider's message id, handler `sms-inbound`) before the provider is
answered, so retries are de-duplicated on every node and a restart loses
nothing; a text that cannot be stored gets `503` so the provider resends it. Outbound SMS goes through the
per-number `ISmsDispatcher` (`SendAsync`, `ResolveProviderNameAsync`), so
different numbers can use different carriers. A **Send SMS** button appears
beside phone-number fields on admin pages.

### SMS Compliance

| Keyword | Synonyms | Effect |
|---|---|---|
| `STOP` | STOPALL, UNSUBSCRIBE, CANCEL, END, QUIT | Closes the conversation, sets **Do not SMS**, sends one confirmation. |
| `START` | UNSTOP, YES | Reverses an opt-out (ignored when not opted out). |
| `HELP` | INFO | Sends the help reply. |

The message is trimmed, trailing `. ! ? , ; :` removed, and compared without
case (`SmsKeywordPolicy.Classify`). An opt-out wins when the message is an
opt-out keyword or starts with one followed by a space or punctuation ("STOP",
"stop." and "STOP please" opt out; "stopping by" and "please stop" do not).
HELP and START must be the whole message. SMS automation uses the same rule
(`OmnichannelSmsComplianceHelper.IsOptOutRequest`). A STOP from a number no
contact holds is recorded against the number (`ContactAddressOptOut`), and every
SMS send path refuses it until it texts START.

A keyword suppresses the entry point's auto-reply for that message. Customize
replies with `SmsKeywordReplySettings`:

```json
{
  "OrchardCore": {
    "CrestApps": {
      "Omnichannel": {
        "Messaging": {
          "Sms": {
            "KeywordReplies": {
              "StopMessage": "You are unsubscribed. Reply START to resubscribe.",
              "HelpMessage": "Reply STOP to unsubscribe.",
              "StartMessage": "You are resubscribed. Reply STOP to unsubscribe."
            }
          }
        }
      }
    }
  }
}
```

- **Quiet hours**: outside the destination queue's business hours in the
  contact's local time, a banner warns; sending is never blocked.
  `SendMessagesDuringQuietHours` only softens the banner.
- **Retries**: a refused outbound message is retried after 1, 5, 15 and 60
  minutes (five attempts). An opt-out refusal is never retried; the contact is
  marked **Do not SMS** and the message failed.
- **Pictures (MMS)**: JPEG, PNG, GIF, WebP, up to 10 per message; the composer
  shrinks still images to fit about 1 MB. Telnyx sends media directly, Twilio
  numbers use the workspace's Twilio sender, other providers refuse picture
  messages. Providers download pictures from signed links built from **Base
  URL**, so set it to the public address. Inbound pictures are copied into the
  tenant's `App_Data` (`MessagingAttachments`), encrypted with data protection.
  On hosts whose file system is replaced on deployment, enable
  `CrestApps.OrchardCore.Omnichannel.Messaging.Azure` and configure
  `CrestApps:Omnichannel:Messaging:AzureAttachments` (`ConnectionString`,
  `ContainerName` and `BasePath`, both Liquid such as `{{ ShellSettings.Name }}`,
  and `CreateContainer`). Pictures stay encrypted before they reach Azure, so
  persist the data protection keys too; incomplete settings log an error and
  keep the local store; existing local files are not moved.

## Set Up Email

1. Enable **Email Messaging Channel** (and **Email Omnichannel Automation**
   for AI email).
2. Add the address at **Interaction center > Management > Omnichannel
   addresses** (type **Email address**, tick **Email**). On its **Email** card
   pick **Send through**: **Orchard Core email service** (site email settings,
   no threading or unsubscribe headers) or **The address's own SMTP server**
   (full headers; use it for bulk mail). Set **Receive mail by**: a provider
   webhook or **Reading the mailbox (IMAP)**, and the **Sending limits**.
3. For webhooks, save **Settings > Communication > Email** once to create the
   key, then point the provider at
   `api/omnichannel/email/inbound/{sendgrid|mailgun|postmark|ses|mime|json}?key=...`
   and its bounce and complaint events at `api/omnichannel/email/events/{provider}`.
4. Add an **Email** entry point under **Interaction center > Management >
   Inbound entry points** routing the addresses to a queue, an agent or an AI
   agent.

Inbound email (webhook or IMAP) goes through one receiver: `Message-ID`
de-duplication in the durable inbox (handler `email-inbound`), quoted history
folded, attachments stored, bounces matched to the email they name, automatic
mail and the business's own addresses never auto-answered. Outbound email is
threaded, embeds attachments (up to 10, 20 MB), and passes a sending governor
(limits, warm-up, per-domain pacing, suppression list, health pauses). Full
setup, deliverability, the **Email suppressions** page, the `EmailSuppressions`
step, AI email automation, extension points and troubleshooting are in
[references/email-channel.md](references/email-channel.md).

## The Inbox

- The list is customer-centric and filters by **All**, **Mine**, **Favorites**
  or **Unassigned**, and by channel. The **Unread only** toggle (route value
  `unread=true`, `MessagingWorkspaceBuilder.BuildInboxAsync(..., unreadOnly, ...)`)
  narrows any filter and its counts to conversations whose `IsRead` is off, the
  same rule as the **Messaging** menu badge; the open customer keeps their row.
- **More filters** narrows the list and its tab counts further: **Assigned to**
  (`agent=`, an agent profile id; only for `ViewAllMessagingConversations`),
  **Queue** (`queue=`; every enabled queue for a supervisor, the agent's own
  queues otherwise) and **Campaign** (`campaign=`). They only narrow what the
  viewer may already see, carry through links, live refresh and the open
  conversation, and show as removable chips. The campaign filter reads
  `MessagingConversation.CampaignId`, recorded from the activity a conversation
  was handed off from, from **Send Text Message**, or by a routing rule that names
  campaigns; other conversations have none.
- The **Search** box (`q=`) searches every page of the list on the server, on
  top of the filters. It matches conversations whose contact or lead has the
  text in its name, or whose customer address contains it; a phone number may be
  typed with spaces, dashes or parentheses. One character only narrows the rows
  on screen. Message text isn't searched. In code, set
  `MessagingInboxNarrowing.Search` for `BuildInboxAsync`, or
  `SearchContactIds` and `SearchAddressTerms` on a `MessagingInboxQuery`.
- The thread header shows the customer and their number; when the conversation
  is linked to a contact or a lead, the name opens it with a **Contact** or
  **Lead** badge, and **Our number** shows the service address. The **Customer**
  card lists every matching contact and lead (**View account**, **View lead**);
  the **AI summary** appears only after an AI hand-off.
- Agents are notified when a conversation is assigned or transferred to them.
- One tab per enabled channel sits above the open conversation, colored by the
  channel's `AccentColor` (SMS green, email blue). Email messages show their
  subject, **Show quoted text** and an automatic-message badge.

## Routing Rules

Ordered, admin-defined rules at **Messaging > Routing rules**
(`ManageMessagingRoutingRules`) give conversations nobody owns (replies to
workflow or broadcast texts, shared-pool threads, waiting messages) to an
agent: signed in to a queue, entitled to a queue, team members, users in roles
or named users, picked by round robin, fewest open conversations or least busy
through Teams. They run on every channel, on a new conversation, a reply, an
agentless automated send (opt-in) and a sweep every minute. Rules travel with
the **Messaging routing rules** deployment step and the `MessagingRoutingRules`
recipe step. See [references/routing-rules.md](references/routing-rules.md).

## Hand-off From AI

While an automated activity handles a contact on an address, the workspace
leaves that contact's texts or emails to the AI. On hand-off the whole
transcript is copied into the conversation once (provider message ids prevent
duplicates), and the workspace owns the thread from then on. The workspace
implements `IOmnichannelHandoffService` for messaging channels.

## Permissions

| Permission | Grants |
|---|---|
| `UseMessagingWorkspace` | Open the inbox; visibility comes from the next three |
| `ViewOwnMessagingConversations` | Conversations assigned to you or sent to an address you own that no colleague claimed |
| `ViewQueueMessagingConversations` | Also unclaimed conversations of your queues, within your agent entitlements |
| `ViewAllMessagingConversations` | Every conversation, including unrouted ones; transfer any |
| `SendGroupMessages` | Broadcasts and multi-recipient messages |
| `SendMessagesDuringQuietHours` | Plain quiet-hours notice |
| `ManageMessaging` | **Messaging > Templates** |
| `ManageMessagingRoutingRules` | **Messaging > Routing rules** (Administrator and Supervisor) |

View-all implies queue, which implies own. **Agent** gets
`UseMessagingWorkspace` and `ViewQueueMessagingConversations`; **Supervisor**
gets `UseMessagingWorkspace`, `ViewAllMessagingConversations`,
`SendGroupMessages`, `SendMessagesDuringQuietHours`, `ManageMessaging` and
`ManageMessagingRoutingRules`. There is no per-channel permission. Email
addresses, the **Email suppressions** page and the inbound email settings
need `ManageChannelEndpoints` (**Manage omnichannel addresses**).

Authorize a conversation in code against `ViewAllMessagingConversations`; the
`MessagingConversationAuthorizationHandler` grants narrower access:

```csharp
using CrestApps.OrchardCore.Omnichannel.Messaging.Core;
using CrestApps.OrchardCore.Omnichannel.Messaging.Core.Models;

if (!await _authorizationService.AuthorizeConversationAsync(User, conversation, ConversationOperation.Send))
{
    return Forbid();
}
```

`ConversationOperation` is `View`, `Send`, `Claim`, `Close`, `Snooze` or
`Transfer`.

## Templates, Broadcasts and Workflows

- **Templates** (`ManageMessaging`) are reply templates with a **Name** and
  **Body**, exported by the **Messaging templates** deployment step. With
  **Fill in placeholders** (`FillsPlaceholders`, on for new templates) the body's
  Liquid placeholders, such as `{{ Contact.DisplayName }}`, are filled in by
  `IMessageTemplateRenderer.RenderAsync(template, models)` in restricted Liquid
  that reads only the given models (never the request or site); a body whose
  placeholders don't parse is refused on save and import. Templates written
  before placeholders keep `FillsPlaceholders` off and are inserted verbatim.
- A template's `Scope` is empty for the messaging workspace, which offers only
  unscoped templates. Another module offers its own templates from the same
  page by registering a scope (the editor then shows **Used for**); an unknown
  scope from another site's recipe is kept. Register one with
  `services.AddMessageTemplateScope("Tickets", LocalizationSource.Create<Startup>("Tickets"))`
  and render with the record under the name the body reads, such as
  `Contact` or `Ticket`.
- **Broadcasts** (`SendGroupMessages`) send one message to many recipients
  (contacts and leads reachable on the channel, plus typed addresses), each on
  their own, from one sending address, in the background, on any channel whose
  capabilities allow broadcasts (with a **Subject** on email). The Outreach
  engine sends them, 50 recipients per batch (`OutreachRunId` tracks the run);
  opted-out recipients are skipped (`SkippedCount`), a refused send counts as
  failed (it is not retried), a batch that throws is retried with back-off from
  1 minute doubling to 30 (five attempts) and then stops the run, and a number
  listed twice gets one message. They cannot be cancelled once queued. **Send to**
  can name an audience instead, such as a mailing list (`AudienceProvider`
  `MailingList` and `AudienceId` in the recipe step; needs **Manage mailing lists**).
  On email, bulk mail needs an address that sends through its own SMTP server.
- A broadcast opens no conversation: a recipient who already has one gets the
  message in it (not reopened, marked read or reassigned), anyone else gets a
  conversation when they reply, with the broadcast in it. A refused send to
  someone without a conversation leaves nothing behind. A message the channel
  holds back (an email address at its limit) counts in `QueuedCount` and the
  broadcast shows **Sending** until the outbox sends it or gives up.
- Broadcasts travel as drafts through the **Messaging broadcasts** deployment
  step and the `MessagingBroadcasts` recipe step: delivery state is never
  exported, an import never queues a message, and a queued or sent broadcast on
  the target is left alone. Recipients are personal data.
- With `OrchardCore.Workflows`, the SMS channel adds the **Send Text Message**
  task (`SendTextMessageTask`: `From`, `To`, `Body`, optional `UserName` and
  `Campaign`, by default the campaign of the event that started the workflow;
  outcomes **Done** and **Failed**), which sends into the customer's conversation.
- With `OrchardCore.DataPipelines.Core`, a **Messaging** data source exposes
  conversations and messages to report builders (`orchardcore-reports`).

```json
{
  "steps": [
    {
      "name": "OmnichannelMessageTemplate",
      "Templates": [
        {
          "ItemId": "2hb7c4x9m1q6z3v8k5r0t2n7y",
          "Name": "Opening hours",
          "Body": "Hi {{ Contact.DisplayName }}, we are open Monday to Friday, 8am to 6pm.",
          "FillsPlaceholders": true
        }
      ]
    },
    {
      "name": "MessagingBroadcasts",
      "Broadcasts": [
        {
          "ItemId": "4bc00000000000000000000001",
          "Name": "Holiday hours",
          "Channel": "sms",
          "ServiceAddress": "+12025550100",
          "Body": "We close at noon on Friday.",
          "Recipients": [ "+12025550101", "+12025550102" ]
        }
      ]
    }
  ]
}
```

Routing travels with entry points through the `ContactCenterEntryPoint`
deployment step (`orchardcore-contact-center`).

## Configuration

| Section | Options class | Settings |
|---|---|---|
| `CrestApps:Omnichannel:Messaging` | `MessagingWorkspaceOptions` | `InboxPageSize` (50), `ConversationLockTimeoutSeconds` (10), `ConversationLockExpirationSeconds` (30), `OutboxBatchSize` (200), `MaxMessagesPerPassPerEndpoint` (20), `MaxInboundAttachmentBytes` (10 MB), `MaxInboundAttachments` (10), `AttachmentLinkLifetimeHours` (72) |
| `CrestApps:Omnichannel:Messaging:RoutedDistribution` | `MessagingRoutedDistributionOptions` | `PickupGraceMinutes` (5), `MaxReassignmentAttempts` (2), `VoiceCapacityWeight` (3) |
| `CrestApps:Omnichannel:Messaging:Sms:KeywordReplies` | `SmsKeywordReplySettings` | `StopMessage`, `HelpMessage`, `StartMessage` |

In the root `appsettings.json` put these under the `OrchardCore` key; a tenant
file starts at `CrestApps`. Routed distribution pushes conversations only to
agents who are **Available** with the inbox open, and re-pools unpicked ones.

## Monitoring

The meter and activity source `CrestApps.OrchardCore.Messaging` (matched by
`CrestApps.OrchardCore.*`, see `orchardcore-opentelemetry`) emit
`crestapps.messaging.*`: `send.duration` (`channel`, `provider`, `result`),
`outbox.retry`, `optout`, `delivery` and `delivery.latency` (Telnyx receipts
only), `inbound.duration` and `inbound.lag`, `route`, `assignment`,
`sla.breached`, `reassigned`, `first_response.duration`, `broadcast` and
`broadcast.recipient`, plus the AI SMS instruments (`ai.turn.duration`,
`ai.handoff`, `ai.respond_decision`, `activity.start`). Spans:
`crestapps.messaging.send`, `.inbound`, `.route`, `.ai.turn`. No metric carries
a phone number, an id or a body. Log event ids: 18000-18099 Messaging.Core,
18100-18199 Messaging.Sms.Core. The background tasks report on
`crestapps.background_task.*`. Delivery and assignment counters are approximate
(recorded before commit).

## Real Time

The workspace maps its own `MessagingHub` with
`SignalRHubRoutes.GetHubPath<MessagingHub>()` on Orchard Core SignalR (see
`orchardcore-signalr`). New messages, receipts and assignment changes are
pushed; missed pushes are caught up by polling. Other admin pages show a notice
when a customer writes or a conversation is transferred, and **Messaging >
Inbox** shows the waiting count. Each notification is logged at `Information`.

## Add a Channel

Implement `IMessagingChannel` and register it with
`services.AddMessagingChannel<TChannel>()`, plus an address capability and an
entry point channel. Outbound messages carry `ConversationId`, `ReplyTo`,
`Purpose` and `Attachments` (set `Attachments.DeliveredAsLinks = false` to
embed files); channel data on a message goes in its entity properties. Inbound
receivers call `IMessagingInboundProcessor.ProcessAsync`; channel-only rules
are `IMessagingInboundHandler`s; delivery receipts go to
`IMessagingConversationService.ApplyDeliveryReceiptAsync`. Automate a channel
with `IAutomatedMessagingChannel` and `services.AddAutomatedMessagingChannel<T>()`.
See [references/adding-a-channel.md](references/adding-a-channel.md).

## AI Tools

With Orchard Core AI Agent (`CrestApps.OrchardCore.AI.Agent`) on, these tools can be ticked on an AI profile, an agent or a chat interaction, and the ones that ask for no approval on the MCP server. Each needs the permission of the matching admin action, checked for the person chatting on every call; `*` marks the ones that ask for approval.

- `listMessagingConversations`, `getMessagingConversation`, `sendMessagingMessage`*, `updateMessagingConversation`, `transferMessagingConversation`, `setMessagingAvailability`, `listMessagingBroadcasts`, `sendMessagingBroadcast`*

The ready-made `customer-service-agent` agent uses them, and a role needs **Access AI agent - *agent name*** to reach it in a chat.

See `orchardcore-ai-tools` and `orchardcore-ai-agent`.

## Related Skills

- `orchardcore-contact-center` - text and email entry points, queues, agents
- `orchardcore-omnichannel-sms` - AI SMS automation
- `orchardcore-omnichannel-management` - addresses, activities, loads, cadences, consent
- `orchardcore-email`, `orchardcore-sms` - Orchard Core email and SMS providers

## Upgrading from 2.x

- The SMS Portal (`CrestApps.OrchardCore.Omnichannel.Sms.Portal`) is replaced.
  Enable **SMS Messaging Channel**; the first workspace migration imports
  conversations, templates, broadcasts, each SMS endpoint's routing (as a text
  entry point) and role permissions. Agents turn **Available** back on.
- `SmsNumberRoute` is retired: routing lives on inbound entry points and the
  provider on the SMS omnichannel address.
- Rename configuration: `CrestApps:Sms:Workspace` to
  `CrestApps:Omnichannel:Messaging`, `CrestApps:Sms:RoutedDistribution` to
  `CrestApps:Omnichannel:Messaging:RoutedDistribution`,
  `CrestApps:Sms:Portal:KeywordReplies` to
  `CrestApps:Omnichannel:Messaging:Sms:KeywordReplies`.
- `UseMessagingWorkspace` no longer implies the other permissions. A migration
  grants `ViewQueueMessagingConversations` to every role that could use the
  workspace; review roles that should see everything and grant
  `ViewAllMessagingConversations` explicitly.
- `IMessagingConversationAuthorizationService` is removed; use
  `IAuthorizationService.AuthorizeConversationAsync`.
- `SmsMessagingChannel` takes `IContactMethodsAccessor` and
  `IOmnichannelContactPhoneLookup`; register `services.AddContactMethods()` when
  you build it by hand.
- The Broadcasts and Templates lists render through Orchard Core's `AdminList`
  (list names `MessagingBroadcasts`, `MessagingTemplates`; see
  `orchardcore-admin-lists`).
- `MessagingFileFormat`, `MessagingFileFormats` and `MessagingFileSignature`
  moved to `CrestApps.OrchardCore.Attachments.Models` as `FileFormat`,
  `FileFormats` and `FileSignature`; Messaging attachments keep their own store.
- `MessagingWorkspaceBuilder` takes `IMessageTemplateRenderer`; a migration adds
  the template `Scope` column.
- The outbox reads a dedicated index of waiting messages (`MessagingOutboxIndex`,
  backfilled by a migration); it used to scan the oldest outbound messages and
  missed retries once a tenant had sent more than one batch.
- Broadcasts no longer open a conversation per recipient; code that expected
  one per recipient must wait for the reply.
- `IMessagingChannel` gained the optional `AccentColor`; `MessagingOutboundMessage`
  gained `ConversationId`, `ReplyTo`, `Purpose` and `Attachments`, and
  `MessagingAttachmentCapabilities` gained `DeliveredAsLinks`.
- Messaging references Outreach with `PrivateAssets="none"`, so a site that
  installs Messaging loads Outreach as a module; before the fix the broadcast
  task failed every minute resolving `IOutreachEngine`.
