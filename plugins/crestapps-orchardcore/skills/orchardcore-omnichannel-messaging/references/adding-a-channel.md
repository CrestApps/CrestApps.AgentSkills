# Adding a Messaging Channel

A channel is its own feature that depends on
`CrestApps.OrchardCore.Omnichannel.Messaging` (category **Contact Center**). It
answers only what differs between channels; routing, routing rules, ownership,
SLA, templates, broadcasts, outbox retries, AI hand-off, permissions and the UI
are shared. Never add `if (channel == "X")` to the workspace; extend
`IMessagingChannel` or `MessagingChannelCapabilities` instead. SMS
(`SmsMessagingChannel` in `CrestApps.OrchardCore.Omnichannel.Messaging.Sms.Core`)
and email (`EmailMessagingChannel` in
`CrestApps.OrchardCore.Omnichannel.Messaging.Email.Core`, see
[email-channel.md](email-channel.md)) are the references.

## Contract

`IMessagingChannel` (namespace `CrestApps.OrchardCore.Omnichannel.Messaging.Core.Channels`):

| Member | Purpose |
|---|---|
| `Name`, `DisplayName`, `IconCssClass`, `Order` | Identity. `Name` is stored on every conversation, message and address, so it never changes. Reuse `OmnichannelConstants.Channels` when one exists. |
| `AccentColor` | Optional (default `null`, the neutral color). CSS color of the channel's active tab, such as `var(--bs-success)` for SMS and `var(--bs-primary)` for email. |
| `Capabilities` | `MessagingChannelCapabilities`: `SupportsSubject`, `Attachments`, `SupportsDeliveryReceipts`, `SupportsBroadcast` (default `true`), `ObservesQuietHours`, `MaxBodyLength`, `AddressesArePhoneNumbers`. With `SupportsSubject` the composer and broadcasts show a subject line and each message keeps it (`message.GetSubject()`). |
| `NormalizeAddress`, `FormatAddress`, `IsValidAddress`, `IsValidNewAddress` | The normalized address is the conversation key, so every spelling must normalize to one string. |
| `SendAsync(MessagingOutboundMessage, cancellationToken)` | Send one message; return `MessageDispatchResult.Success(providerMessageId)`, `Failed(...)` or `Deferred(retryAfterUtc, reason)` (held back, not a failed attempt). |
| `IsOptedOutAsync(contact, address, cancellationToken)` | Ask `IConsentService` for the channel, so an opt-out on any record holding the address counts. |
| `GetContactAddresses`, `FindContactIdsAsync`, `SearchContactIdsByAddressAsync` | How a CRM contact is reached and recognized. Read addresses through `IContactMethodsAccessor`. |

`MessagingOutboundMessage` carries `ServiceAddress`, `ContactAddress`,
`ConversationId`, `ReplyTo` (the inbound `OmnichannelMessage` it answers, when
known), `Purpose` (`Reply`, `AutoReply`, `Broadcast`, `Automation`,
`Outreach`), `Subject`, `Body`, `MediaUrls` and `Attachments`, so a channel can
thread replies and mark bulk or automatic mail. Keep channel-specific data on a
message (email headers, for example) in its entity properties with `Put<T>()`,
never in new `OmnichannelMessage` properties.

`MessagingAttachmentCapabilities` lists `Formats` (from the shared
`FileFormats` of the Attachments building block, such as `Images`,
`Documents` or `All`, or a `FileFormat` of your own), `MaxCount`,
`MaxTotalBytes`, `ShrinkImagesToFit` and `DeliveredAsLinks` (default `true`:
`SendAsync` gets signed public links in `MediaUrls`; `false`, as email does:
the files arrive in `Attachments` to read from the attachment store and no
public link is made). A format with a signature is matched by the file's
bytes, one without by its extension. `FileFormat`, `FileFormats` and
`FileSignature` live in `CrestApps.OrchardCore.Attachments.Models` (package
`CrestApps.OrchardCore.Attachments.Abstractions`).

## Skeleton

```csharp
using CrestApps.OrchardCore.Consent;
using CrestApps.OrchardCore.Omnichannel.Core.Services;
using CrestApps.OrchardCore.Omnichannel.Messaging.Core.Channels;
using CrestApps.OrchardCore.Omnichannel.Messaging.Services;
using Microsoft.Extensions.Localization;
using OrchardCore.ContentManagement;

namespace MyCompany.OrchardCore.Messaging.WhatsApp;

public sealed class WhatsAppMessagingChannel : IMessagingChannel
{
    public const string ChannelName = "WhatsApp";

    private static readonly MessagingChannelCapabilities _capabilities = new()
    {
        SupportsSubject = false,
        SupportsDeliveryReceipts = true,
        SupportsBroadcast = true,
        ObservesQuietHours = true,
        AddressesArePhoneNumbers = true,
    };

    private readonly IContactMethodsAccessor _contactMethods;
    private readonly IConsentService _consentService;
    private readonly IStringLocalizer S;

    public WhatsAppMessagingChannel(
        IContactMethodsAccessor contactMethods,
        IConsentService consentService,
        IStringLocalizer<WhatsAppMessagingChannel> stringLocalizer)
    {
        _contactMethods = contactMethods;
        _consentService = consentService;
        S = stringLocalizer;
    }

    public string Name => ChannelName;

    public LocalizedString DisplayName => S["WhatsApp"];

    public string IconCssClass => "fa-brands fa-whatsapp";

    public string AccentColor => "var(--bs-teal)";

    public int Order => 20;

    public MessagingChannelCapabilities Capabilities => _capabilities;

    public string NormalizeAddress(string address)
        => string.IsNullOrWhiteSpace(address) ? null : address.Trim();

    public string FormatAddress(string address)
        => address;

    public bool IsValidAddress(string address)
        => !string.IsNullOrWhiteSpace(address) && address.StartsWith('+');

    public Task<MessageDispatchResult> SendAsync(MessagingOutboundMessage message, CancellationToken cancellationToken = default)
    {
        // Send message.Body from message.ServiceAddress to message.ContactAddress through the provider.
        return Task.FromResult(MessageDispatchResult.Success());
    }

    public async Task<bool> IsOptedOutAsync(ContentItem contact, string address, CancellationToken cancellationToken = default)
    {
        // Use the consent channel your feature records opt-outs under.
        var consent = await _consentService.GetAsync(ConsentChannels.Sms, address, contact?.ContentItemId, cancellationToken);

        return consent.HasOptedOut;
    }

    public IReadOnlyList<string> GetContactAddresses(ContentItem contact)
        => contact is null
            ? []
            : _contactMethods.Get(contact).PhoneNumbers
                .Select(number => NormalizeAddress(number.PhoneNumber))
                .Where(number => number is not null)
                .ToArray();

    public Task<IReadOnlyList<string>> FindContactIdsAsync(string address, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>([]);

    public Task<IReadOnlyList<string>> SearchContactIdsByAddressAsync(
        string term,
        IReadOnlyCollection<string> contactTypes,
        int take,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>([]);
}
```

Replace the two lookup stubs with real queries (SMS uses
`IOmnichannelContactPhoneLookup`; email reads `OmnichannelContactEmailAddressIndex`).

## Registration

```csharp
public override void ConfigureServices(IServiceCollection services)
{
    services.AddContactMethods();
    services.AddMessagingChannel<WhatsAppMessagingChannel>();

    services.AddOmnichannelAddressCapability(OmnichannelAddressTypes.PhoneNumber, WhatsAppMessagingChannel.ChannelName, capability =>
    {
        capability.DisplayName = S["WhatsApp"];
        capability.Description = S["Messages sent and received on this number in the messaging workspace."];
        capability.CardName = S["WhatsApp"];
    });

    services.AddEntryPointChannel(WhatsAppMessagingChannel.ChannelName, channel =>
    {
        channel.DisplayName = S["WhatsApp"];
        channel.Description = S["Routes the conversations of its numbers to a queue or an agent."];
    });

    services.Configure<ActivityChannelOptions>(options =>
        options.AddChannel(WhatsAppMessagingChannel.ChannelName, entry => entry.DisplayName = S["WhatsApp"]));
}
```

The workspace stores and validates the channel's addresses through the channel
(`MessagingChannelEndpointAddressPolicy`) and adds the inbound routing editor.
Add per-address settings with a `DisplayDriver<OmnichannelChannelEndpoint>`
whose shape root carries `data-address-capability="WhatsApp"`, placed on a card
(`.Location(l => l.Zone("Content", "1").Card(_whatsAppSource, "3"))`, with
`private static readonly LocalizationSource _whatsAppSource = LocalizationSource.Create<TDriver>("WhatsApp");`); validate
or prepare them on save with an `IChannelEndpointRule`. A channel that paces
bulk sends implements `IOmnichannelSendPacer` (email does).

To let the AI work the channel, implement `IAutomatedMessagingChannel`
(`CrestApps.OrchardCore.Omnichannel.Automation.Core`) and register
`services.AddAutomatedMessagingChannel<T>()` and
`services.AddEntryPointAIAgentChannel(channelName)`; see
[email-channel.md](email-channel.md#ai-email-automation).

## Inbound and Receipts

1. Verify the provider signature in your webhook and commit the delivery to the
   provider webhook inbox (`IProviderWebhookInbox.AcceptAsync`, keyed on the
   provider message id) so retries are de-duplicated. The inbox contracts are in
   `CrestApps.OrchardCore.Webhooks.Abstractions` (namespace
   `CrestApps.OrchardCore.Webhooks`); depend on the
   `CrestApps.OrchardCore.ContactCenter.ProviderInbox` feature and process with
   an `IProviderWebhookInboxHandler` that declares `WebhookHandlerReplaySafety`.
   Read agents with `IAgentProfileReader` and queue membership with
   `IAgentQueueMembershipReader` (Contact Center Abstractions) instead of
   referencing Contact Center Core.
2. Build an `OmnichannelMessage` with `Channel`, `ServiceAddress`,
   `CustomerAddress`, `Content`, `IsInbound = true`, `ProviderMessageId`,
   `CreatedUtc` and any `MediaReferences`, and call
   `IMessagingInboundProcessor.ProcessAsync`. The workspace finds or creates the
   conversation, routes it (entry point, then routing rules), starts the
   first-response clock, stores and notifies.
3. Put channel-only rules (keywords, consent windows, automatic-reply loops) in
   an `IMessagingInboundHandler` (`Order`, `ReceivingAsync`, `ReceivedAsync`);
   set `MessagingInboundContext.SuppressAutomatedReplies` to silence
   auto-replies.
4. Report receipts with `IMessagingConversationService.ApplyDeliveryReceiptAsync`
   (`MessageDeliveryReceipt`: `Channel`, `ServiceAddress`, `ContactAddress`,
   `ProviderMessageId`, `Status`, `ErrorCode`). Map provider refusals onto
   `OmnichannelConstants.MessagingErrorCodes` (`recipient_rejected`, `deferred`,
   `sender_blocked`).
5. A provider that serves media only to its own account registers an
   `IMessagingMediaRequestAuthenticator`. For SMS providers, picture sending is
   `ISmsMediaDispatchProvider` on the provider, or an `ISmsMediaSender`
   registered under the provider name.
