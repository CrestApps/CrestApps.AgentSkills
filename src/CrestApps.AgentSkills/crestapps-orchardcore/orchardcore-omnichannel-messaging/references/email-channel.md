# Email Channel and AI Email Automation

Email is a channel of the messaging workspace beside SMS. A customer's email
lands on their conversation, an agent answers it in the workspace and the answer
leaves as an email in the same thread. An email entry point decides who answers
each address: a queue, an agent or (with automation) an AI agent. The channel
works with any provider: each address picks how it sends and how its mail
comes in.

## Features

| Feature | ID | Depends on |
|---|---|---|
| Email Messaging Channel | `CrestApps.OrchardCore.Omnichannel.Messaging.Email` (`MessagingConstants.Feature.Email`) | `CrestApps.OrchardCore.Omnichannel.Messaging`, `CrestApps.OrchardCore.ContactCenter.ProviderInbox`, `CrestApps.OrchardCore.Consent` (E-mail Preferences, turned on once by a migration on upgraded sites), `OrchardCore.Email` |
| Email Omnichannel Automation | `CrestApps.OrchardCore.Omnichannel.Email` (`OmnichannelConstants.Features.EmailAutomation`) | `CrestApps.OrchardCore.AI`, `CrestApps.OrchardCore.AI.Chat.Core`, `CrestApps.OrchardCore.Omnichannel.Managements`, the Email Messaging Channel, `CrestApps.OrchardCore.ContactCenter.BusinessHours` |

Both are in the **Contact Center** category. The channel's contracts live in
`CrestApps.OrchardCore.Omnichannel.Messaging.Email.Core`; the automation engine
shared with any automated messaging channel lives in
`CrestApps.OrchardCore.Omnichannel.Automation.Core` (namespace
`CrestApps.OrchardCore.Omnichannel.Automation`).

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.Omnichannel.Messaging.Email",
        "CrestApps.OrchardCore.Omnichannel.Email"
      ],
      "disable": []
    }
  ]
}
```

Install the CrestApps packages in the web/startup project. The channel name is
`Email` (`OmnichannelConstants.Channels.Email`, `EmailChannelConstants.ChannelName`).

## Set Up an Address

1. Go to **Interaction Center > Management > Omnichannel Addresses** (permission
   `ManageChannelEndpoints`), add an address of type **Email address** and tick
   **Email**. Addresses are stored and matched in lower case.
2. On the **Email** card set **Sender name**, **Signature**, **Default subject**
   and **Send through**:
   - **Orchard Core email service** sends with the site's email settings
     (**Settings > Communication > Email**); **Email provider** picks one or
     uses the site's default. It cannot set headers, so replies thread by their
     `Re:` subject and bulk mail has no `List-Unsubscribe` header (the card warns).
   - **The address's own SMTP server** (**SMTP server**, port, security
     **Automatic**, **STARTTLS**, **SSL/TLS** or **None**, **SMTP user name**,
     **SMTP password**, **Test connection**) sets `Message-ID`, `In-Reply-To`,
     `References`, `Auto-Submitted` and the one-click unsubscribe header. Use it
     for addresses that send broadcasts or campaigns, including a sending
     service's SMTP relay.
3. Set **Receive mail by**: **Not receiving (send only)**, **My email provider
   posts it to a webhook** or **Reading the mailbox (IMAP)**.
4. Under **Sending limits**, set **Emails per hour** (200), **Emails per day**
   (2,000), **Emails per hour to one domain** (0, no limit), **Seconds between
   emails** (2), **Warm up this address** with **First day's emails** (50), and
   **Pause bulk sending when bounces or spam complaints run high** (on).
5. Create an email entry point at **Interaction Center > Management > Inbound
   Entry Points** (channel **Email**). Its **Addresses** field lists the email
   addresses; **Route to** picks a queue, an agent or, with automation, an AI
   agent. Distribution, hours and auto-replies work as for text entry points.

The settings are the address's `EmailAddressSettings` entity property
(`TransportName` `OrchardCore` or `Smtp`, `ProviderName`, `Smtp`, `Limits`,
`InboundMode` `None`, `Webhook` or `Mailbox`, `Mailbox`). Passwords are stored
protected and sealed to the host, port, security, user name and server they
were saved with, so a password copied by a recipe, an import or the API to
other settings is never sent: type it again after changing any of them. Leave a
password box empty to keep the stored one.

## Receive Mail

### Webhook

Save **Settings > Communication > Email** once (with `ManageChannelEndpoints`)
to create the site's webhook key; the **Inbound email** tab then lists every
webhook address, and **Create a new webhook key** replaces a leaked key (every
provider must then be updated). The key travels as the `key` query value or the
`X-Webhook-Key` header. Without a key the endpoints answer as if they did not
exist.

| Route | Purpose |
|---|---|
| `POST ~/api/omnichannel/email/inbound/{provider}` | Inbound mail: `sendgrid`, `mailgun`, `postmark`, `ses`, `mime`, `json` |
| `POST ~/api/omnichannel/email/events/{provider}` | Bounces, complaints, blocks and deferrals: `sendgrid`, `mailgun`, `postmark`, `ses`, `json` |
| `GET` and `POST ~/email-preferences?token=...` | Unsubscribe page and one-click unsubscribe: the site's e-mail preferences page of E-mail Preferences (`orchardcore-email-preferences`), not a route of the channel |

- Mailgun: paste the **Mailgun HTTP webhook signing key** so every call's
  signature is checked; until then each call is logged as a warning.
- Amazon SES: an SNS action with UTF-8 or Base64 encoding; the subscription is
  confirmed automatically. List the topic ARNs in **Allowed Amazon SNS topics**.
- `mime`: post the raw RFC 822 message (body, or an `email` form field or
  file); pass the envelope recipient as `to` or `X-Envelope-To` for a Bcc.
- `json`: for Power Automate, Zapier, Make, n8n or a Gmail Apps Script.

```json
{
  "from": "Ann Lee <ann@example.com>",
  "to": [ "support@contoso.com" ],
  "subject": "Order 1042",
  "text": "Hi, where is my order?",
  "messageId": "<CAF1@mail.example.com>",
  "inReplyTo": "<sent-1@contoso.com>",
  "headers": { "Auto-Submitted": "no" },
  "attachments": [ { "fileName": "invoice.pdf", "contentType": "application/pdf", "content": "<base64>" } ]
}
```

The body may be an array of these objects, and a `raw` property (the whole
message) wins over the parsed fields. The webhook answers once the email is
committed to the durable inbox and processes it afterwards.

### Mailbox (IMAP)

Fill **IMAP server**, **IMAP user name**, **IMAP password**, **Folder**
(`INBOX`), **Once received** (**Mark it as read** or **Mark it as read and move
it to a folder**), **On first connect** (unread mail of the last N days; 0
reads only new mail) and **Trusted authentication server**. The **Email Mailbox
Reader** background task (every minute) reads each mailbox, backs off up to
once an hour on errors and shows the last error on the card. Mail over 30 MB or
unreadable mail is left unread and logged.

### Inbound Pipeline

Every source builds an `InboundEmail` and calls
`IEmailInboundReceiver.ReceiveAsync`:

1. Mail from one of the business's own addresses is dropped unless its domain
   authenticated (DMARC pass or a DKIM signature by that domain) and its
   `Reply-To` names somebody else (a site form relaying a visitor).
2. A delivery report is believed only when its `Message-ID` is an email this
   site sent to that recipient; it fails the email it names, and a hard bounce
   suppresses the recipient.
3. The address is found in `Delivered-To`, `X-Original-To`, the envelope, `To`
   and `Cc`.
4. Attachments go to the workspace's encrypted attachment store; inline images
   are skipped. The reply is separated from quoted history (shown under **Show
   quoted text**).
5. Automatic mail (`Auto-Submitted`, `Precedence: bulk`, out-of-office) is
   flagged so auto-replies and the AI never answer it.
6. The email is committed to the provider inbox (handler `email-inbound`) under
   its `Message-ID`, then raised as `OmnichannelConstants.Events.EmailReceived`
   and processed by `IMessagingInboundProcessor`.

The customer is matched by any of a contact's or lead's email addresses
(`OmnichannelContactEmailAddressIndex`).

## Send Mail

Agents reply in the workspace (envelope tab, blue accent): the composer shows a
subject line, suggests `Re:` and the latest subject, sends with **Ctrl+Enter**,
and attaches up to 10 files and 20 MB of any document or picture format. The
channel embeds files (`Attachments.DeliveredAsLinks = false`), so no public
link is created. Each send passes `IEmailSendingGovernor`:

- Nothing goes to a suppressed address. Broadcasts, campaign opening emails and
  follow-ups wait their turn under the limits instead of failing; automated
  replies wait for room under the hourly and daily limits; a person's replies
  are counted, never held.
- Failures are classified by SMTP and enhanced status code: `5.1.x` and other
  dead mailboxes suppress the recipient; `5.3`, `5.5`, `5.6` fail that email
  only; `5.7.x` pauses the address's bulk mail (one hour, doubling up to a day);
  `421` and `4.7.x` throttle it (15 minutes, doubling up to four hours).
- A hard bounce, a third soft bounce in two weeks or a spam complaint adds the
  address to the suppression list, which is also an `IConsentSource`
  (`email-suppression-list`), so every send path skips it.
- **Sending health, last 7 days** on the card pauses bulk mail at a 5% bounce or
  0.3% complaint rate until **Resume bulk sending when I save** is ticked.
- Bulk email (broadcasts and outreach email) carries an unsubscribe link when
  the address has **Add an unsubscribe link to bulk and campaign email**
  (`IncludeUnsubscribeLink`) and, over SMTP, the `List-Unsubscribe` and
  `List-Unsubscribe-Post` headers. The link is created with `IUnsubscribeLinks`
  (400 days) and opens the site's e-mail preferences page with the channel's
  `AllEmail` scope (`EmailChannelConstants.UnsubscribeScopeKind`,
  `EmailUnsubscribeScopeHandler`, `StopsAllMarketing = true`, so the page shows
  one **Unsubscribe** button). It opts the address out through
  `IEmailOptOutService` and `IConsentService` and marks every contact holding
  the address **Do not email**. A message that carries its own link
  (`MessagingOutboundMessage.UnsubscribeUrl`, such as a Marketing campaign's,
  which stops one list or all marketing) keeps it, in the headers too.
- Bulk email is refused from an address whose **Send through** is the Orchard
  Core email service, which can't add `List-Unsubscribe` (`EmailBulkSendCheck`).
- Addresses are compared with the shared `EmailAddresses` (`Normalize`,
  `IsUsable`, `WithCanonicalForms`; see `orchardcore-omnichannel`), which
  replaced `OmnichannelEmailAddress`.
- Broadcast emails open no conversation; one opens when a recipient replies. A
  held email counts as queued and the broadcast shows **Sending** until it goes.

The **Email Delivery Log Pruning** task (every 10 minutes) keeps 30 days of the
delivery log, stored in the `EmailDelivery` YesSql collection.

## Email Suppressions

**Interaction Center > Management > Email Suppressions** (permission
`ManageChannelEndpoints`) lists suppressed addresses (columns **Address**,
**Reason**, **Since**) with search, **Add an address** (a dialog), **Remove**
and the bulk **Remove from the list**. The **Email Suppression List**
deployment step exports the list; the `EmailSuppressions` recipe step adds
addresses (an address already listed keeps its first reason). `Reason` is
`HardBounce`, `RepeatedSoftBounces`, `Complaint` or `Manual` (default).

```json
{
  "steps": [
    {
      "name": "EmailSuppressions",
      "Suppressions": [
        { "Address": "ann@example.com", "Reason": "HardBounce", "Detail": "5.1.1 User unknown" }
      ]
    }
  ]
}
```

Add an email address with the `OmnichannelChannelEndpoint` step, then finish
its sending settings and passwords in the admin:

```json
{
  "steps": [
    {
      "name": "OmnichannelChannelEndpoint",
      "ChannelEndpoints": [
        { "ItemId": "4em00000000000000000000001", "DisplayText": "Support", "AddressType": "EmailAddress", "Value": "support@contoso.com", "Capabilities": [ "Email" ] }
      ]
    }
  ]
}
```

## AI Email Automation

With **Email Omnichannel Automation** enabled:

- **Load Activities** offers the **Email** channel. An **Automatic** load sends
  each contact an opening email from the load's or subject flow's address, to
  their first valid email address.
- The opening email is the AI profile's **Start the conversation
  automatically** message; a first line `Subject: ...` becomes the subject,
  otherwise the address's **Default subject** is used.
- The AI answers replies in the same thread after a settle of 15 seconds (or
  the load's reply delay, at most five minutes) that batches emails sent
  together; there is no typing delay.
- A reply that only asks to unsubscribe ("unsubscribe", "remove me", "stop")
  opts the address out, marks the contact **Do not email** and ends the activity.
- Conclusion and disposition use the `email-conclusion-analysis` prompt;
  handoff copies the transcript and a summary to a workspace conversation on
  the handoff queue, as for SMS.
- On an email entry point, **Route to** gains **AI agent** (field **AI agent**,
  a Chat profile) so the AI answers a customer's first email. A person takes
  the message instead when the entry point is closed, a person already has an
  open conversation, or the customer's last AI conversation ended under an
  hour ago.
- **Automated Email Follow-Ups** (every 5 minutes) sends cadence follow-ups
  under the opening subject within business hours, with the unsubscribe link.
  **Automated Email Owed-Reply Recovery** (every 10 minutes) answers a customer
  email from the last 30 minutes lost to a restart.

Safeguards: the customer's subject reaches the AI inside the customer message
(one line, 200 characters), never as an instruction; the profile's own tools
are not offered (only the transfer to a person); a redelivered message is
answered once; at most five AI messages per conversation per hour, then handoff;
when the should-respond check cannot decide, nothing is sent. Automated replies
count against the address's limits and pauses. Usage is recorded under the
`Email` AI usage category.

Starting points: the **Customer care by email** (`email-customer-care`) and
**Qualify leads by email** (`email-qualify-leads`) AI profile templates
(category **Email**) and the **Email Writing Style** prompt
(`email-writing-style`).

## Personal Data

`EmailPersonalDataContributor` exports and erases a person's emails (kept as
empty records, files deleted), their delivery log entries (recipient and server
text removed) and their suppression note (the suppression stays). The AI
conversations of their activities go with the Omnichannel Activities
contributor.

## Extend

| Extension | Contract | Register |
|---|---|---|
| Another sending provider (HTTP API) | `IEmailTransport` (`Name`, `DisplayName`, `SupportsHeaders`, `SendAsync`) | `services.AddEmailTransport<T>()`; it appears in **Send through** |
| Another inbound webhook format | `IInboundEmailWebhookParser` (`Name`, `ParseAsync`) | `services.AddInboundEmailWebhookParser<T>()`; served at `api/omnichannel/email/inbound/{name}` |
| Another bounce and complaint format | `IEmailDeliveryEventParser` | `services.AddEmailDeliveryEventParser<T>()`; served at `api/omnichannel/email/events/{name}` |
| Another inbound source (Graph subscription, push API) | Build an `InboundEmail` | Call `IEmailInboundReceiver.ReceiveAsync(email, source)` |
| Another automated channel | `IAutomatedMessagingChannel` | `services.AddAutomatedMessagingChannel<T>()` plus `services.AddEntryPointAIAgentChannel(channel)` |

```csharp
using CrestApps.OrchardCore.Omnichannel.Messaging.Email.Models;
using CrestApps.OrchardCore.Omnichannel.Messaging.Email.Transports;
using CrestApps.OrchardCore.Omnichannel.Messaging.Services;
using Microsoft.Extensions.Localization;

namespace MyCompany.OrchardCore.Email;

public sealed class ContosoMailTransport : IEmailTransport
{
    private readonly IStringLocalizer S;

    public ContosoMailTransport(IStringLocalizer<ContosoMailTransport> stringLocalizer)
    {
        S = stringLocalizer;
    }

    // Stored on every address that uses it, so it never changes.
    public string Name => "ContosoMail";

    public LocalizedString DisplayName => S["Contoso Mail API"];

    public bool SupportsHeaders => true;

    public async Task<MessageDispatchResult> SendAsync(EmailTransportMessage message, EmailAddressSettings settings, CancellationToken cancellationToken = default)
    {
        // Post message.FromAddress, ToAddress, Subject, TextBody, HtmlBody, Headers and Attachments to the API.
        // Return a refusal instead of throwing, and the sent Message-ID as the provider message id.
        await Task.CompletedTask;

        return MessageDispatchResult.Success(message.MessageId);
    }
}
```

Register it with `services.AddEmailTransport<ContosoMailTransport>();` in a
startup that requires `CrestApps.OrchardCore.Omnichannel.Messaging.Email`.

## Troubleshooting

| Symptom | Check |
|---|---|
| Webhook returns 404 | No webhook key yet: save **Settings > Communication > Email**. |
| Webhook returns 401 or is refused | Wrong `key`; after **Create a new webhook key**, update every provider. |
| Mailbox never reads | The card's error; for Google use an app password, for Microsoft 365 allow IMAP sign-in. |
| Mail from the site's own form is ignored | The form must send from the business domain with DKIM or SPF and DMARC; Mailgun, Postmark, `mime` and `json` carry no authentication result. |
| Replies do not thread in Outlook or Gmail | Use **The address's own SMTP server**; the Orchard Core email service sets no headers. |
| "The stored password was saved for other settings" | Type the password again after changing host, port, security or user name. |
| Campaign mail trickles out | Limits, warm-up and per-domain pauses are working; raise limits gradually on a dedicated sending service. |
| Bulk mail stopped | Sending health paused it; clean the list and tick **Resume bulk sending when I save**. |
| An address never receives anything | It is on **Email Suppressions**, or a contact holding it is **Do not email**. |
| The AI does not answer | The email was automatic, the five-per-hour cap was reached, the entry point is closed, or the should-respond check failed (no chat deployment). |
