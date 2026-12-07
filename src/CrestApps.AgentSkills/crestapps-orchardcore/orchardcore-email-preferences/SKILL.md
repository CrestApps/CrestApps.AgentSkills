---
name: orchardcore-email-preferences
description: Skill for the CrestApps Orchard Core E-mail Preferences module (CrestApps.OrchardCore.Consent), the site's one e-mail preferences page and its signed unsubscribe links. Covers IUnsubscribeLinks and unsubscribe scopes, the themed email-preferences page, the RFC 8058 one-click POST, consent purposes with ConsentPurposes.Marketing, address opt-outs, the ConsentAddressOptOuts recipe and deployment step, personal data, scope handlers and preference sources, theming the page, and the features that depend on it (Email Messaging Channel, Marketing, Mailing Lists, Outreach runs). Use this skill when requests mention unsubscribe links, e-mail preferences, one-click unsubscribe, List-Unsubscribe, stop all marketing, consent purposes, marketing opt-outs or a module that sends marketing e-mail. Strong matches include IUnsubscribeLinks, UnsubscribeScope, IUnsubscribeScopeHandler, AddUnsubscribeScope, IEmailPreferenceSource, ConsentPurposes, ConsentAddressOptOut and EmailPreferencesController.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core E-mail Preferences

## One Unsubscribe Link for Every Marketing E-mail

You are an Orchard Core expert. The **E-mail Preferences** module (`CrestApps.OrchardCore.Consent`) gives every marketing e-mail of the solution one signed unsubscribe link to one themed page, `email-preferences?token=…`, where the person stops the list or campaign the e-mail came from, or all marketing e-mail. It adds consent **purposes** to the shared consent service and keeps a "stop all marketing" for an address, also for a person who is neither a customer nor a CRM contact.

### Guidelines

- The feature is dependency only: turn on a feature that needs it (Mailing Lists, Marketing, Email Messaging Channel) or declare `ConsentConstants.Features.Consent` in your own manifest. Install the packages in the web/startup project; reference `CrestApps.OrchardCore.Consent.Abstractions` for the contracts (namespaces `CrestApps.OrchardCore.Consent` and `CrestApps.OrchardCore.Consent.Unsubscribe`).
- Set the site's **Base URL** (**Settings > General**). `IUnsubscribeLinks.CreateUrlAsync` returns `null` without it; Mailing Lists sends no e-mail and Marketing campaign batches fail until it is set. Do the same in your own sender: no link, no marketing e-mail.
- Before a marketing send, ask `IConsentService` with `Purpose = ConsentPurposes.Marketing`. Never send marketing to an address the answer says opted out.
- Never build your own unsubscribe page or token. Create links with `IUnsubscribeLinks` and add a scope kind with `IUnsubscribeScopeHandler` when you need "stop only this".
- A link is a key to the person's preferences: never log it, never put it in a URL you don't send to that person.
- All recipe JSON must be wrapped in `{ "steps": [...] }`.
- All C# classes must use the `sealed` modifier, except View Models.

### Feature

| Feature | ID | Depends on | Registers |
|---|---|---|---|
| E-mail Preferences (dependency only, category Communication) | `CrestApps.OrchardCore.Consent` (`ConsentConstants.Features.Consent`) | Nothing | `IConsentService` (`AddConsent`), the `address-opt-outs` consent source (`AddConsentAddressOptOuts`), `IUnsubscribeLinks` (`AddUnsubscribeLinks`), the page, `ConsentAddressOptOutPersonalDataContributor`; with Recipes and Deployment the `ConsentAddressOptOuts` step |

| Depends on E-mail Preferences | How it uses it |
|---|---|
| Email Messaging Channel (`CrestApps.OrchardCore.Omnichannel.Messaging.Email`) | Bulk mail (broadcasts and outreach e-mail, when the address has **Add an unsubscribe link to bulk and campaign email**) links to the page with its `AllEmail` scope (`EmailUnsubscribeScopeHandler`, `StopsAllMarketing = true`): stops all e-mail and marks every contact holding the address **Do not email**. A message with its own `MessagingOutboundMessage.UnsubscribeUrl` (a campaign) keeps that link. No unsubscribe page of its own |
| Marketing (`CrestApps.OrchardCore.Marketing`) | Campaign links use `AllMarketing`, or the list's scope for a campaign to a mailing list; runs set `OutreachRun.ConsentPurpose = Marketing` |
| Mailing Lists (`CrestApps.OrchardCore.MailingLists`) | `MailingList:{listId}` links (`MailingListUnsubscribeScopeHandler`), the **Your Subscriptions** choices (`MailingListEmailPreferenceSource`), and the `mailing-lists` consent source that unsubscribes every list on a marketing opt-out |
| Outreach runs (`CrestApps.OrchardCore.Outreach`) | `OutreachRun.ConsentPurpose` (with `ConsentChannel`, `ConsentContactKind`) for the engine's consent check; `OutreachConstants.UnsubscribeScopeKindProperty` and `UnsubscribeScopeIdProperty` name the link's scope for a sender that adds one |

A site upgraded with the Email Messaging Channel or Marketing on gets E-mail Preferences turned on once by a migration.

## Consent Purposes

`ConsentQuery.Purpose` and `ConsentChange.Purpose` are open strings; `ConsentPurposes.Marketing` (`Marketing`: newsletters, campaigns, offers) is the one the platform uses. Empty means every purpose.

- An opt-out **with a purpose** blocks questions for that purpose only, so a person who stopped marketing still gets sign-up confirmations, order notices and replies.
- An opt-out **with no purpose** blocks every question. A CRM contact's **Do not email** stops marketing only for a send that names that contact.
- A question **with no purpose** asks only whether every purpose is blocked (a mailing list sign-up asks this way).

| Source (`IConsentSource.Name`) | Keeps | Purposes |
|---|---|---|
| `contact-preferences` (Omnichannel) | Contact **Do not call**, **Do not text**, **Do not email** flags and address opt-outs no contact holds | Answers any purpose; records only no-purpose changes, so "stop all marketing" never sets **Do not email** |
| `customer-marketing` (Customers) | A customer's **Accepts marketing** | `Marketing`; answers questions that name a customer, and records on the named customer or every customer at the address |
| `address-opt-outs` (this module, `AddressOptOutConsentSource`) | `ConsentAddressOptOut`, one per channel, address and purpose | A purpose only; an opt-in deletes it |
| `do-not-call-lists` | The site's do-not-call lists | Phone only |
| `mailing-lists` (Mailing Lists) | Nothing | Reacts only: an `Email` opt-out with `Marketing` or no purpose unsubscribes the address from every list |
| `email-suppression-list` (Email Messaging Channel), `survey-invitations` (Surveys) | Bounces and complaints; survey invitation opt-outs | Read by every send path that asks consent |

```csharp
var status = await consentService.GetAsync(new ConsentQuery
{
    Channel = ConsentChannels.Email,
    Address = email,
    Purpose = ConsentPurposes.Marketing,
}, cancellationToken);

if (status.HasOptedOut)
{
    return; // status.Source names who said no.
}
```

## Unsubscribe Links

`IUnsubscribeLinks.CreateUrlAsync(address, scope)` returns `{BaseUrl}/email-preferences?token=…` (`ConsentConstants.PreferencesPath`), or `null` without an address or a base URL. The token is signed with `SignedTokenService` for the purpose `CrestApps.Consent.Unsubscribe` and holds versioned JSON with the normalized address (`EmailAddresses.Normalize`) and the scope; it lives 400 days (`UnsubscribeLinks.Lifetime`). It rides in the query string because IIS refuses path segments over 260 characters; `email-preferences/{token}` links still work. `TryRead(token, out UnsubscribeTicket ticket)` gives back `Address` and `Scope` for a token of this tenant that has not expired.

| Scope (`UnsubscribeScope { Kind, Id }`) | Id | Handled by | Stops |
|---|---|---|---|
| `AllMarketing` (`UnsubscribeScope.AllMarketing`, `UnsubscribeScopeKinds.AllMarketing`) | empty | this module | All marketing e-mail to the address |
| `MailingList` | the list id | Mailing Lists | One list |
| `AllEmail` | empty | Email Messaging Channel | All e-mail; contacts marked **Do not email** |
| your kind | your id | your `IUnsubscribeScopeHandler` | Whatever your handler stops |

A kind no enabled feature handles is treated as all marketing, the broadest stop.

## The E-mail Preferences Page

`EmailPreferencesController` is anonymous (the signed token is the authorization), themed, and sends `X-Robots-Tag: noindex, nofollow`, `Cache-Control: no-store` and `Referrer-Policy: no-referrer`.

| Request | Route name | What it does |
|---|---|---|
| `GET email-preferences?token=` | `ConsentEmailPreferences` | Shows the page and changes nothing, so mail scanners unsubscribe nobody. A scope link shows **Unsubscribe** and **Stop All Marketing E-mail**; an all-marketing link, or a scope with `StopsAllMarketing`, shows one **Unsubscribe**. A bad or expired token shows *This link doesn't work any more* |
| `POST email-preferences/update?token=` | `ConsentEmailPreferencesUpdate` | The buttons (antiforgery): `stopAll=false` stops the scope, `stopAll=true` also stops all marketing |
| `POST email-preferences/save?token=` | `ConsentEmailPreferencesSave` | **Save Preferences** of **Your Subscriptions** (antiforgery): the switches that are on post as `on` values `{Kind}:{Id}`; each `IEmailPreferenceSource` turns its choices on or off |
| `POST email-preferences?token=` | | RFC 8058 one-click: form value `List-Unsubscribe=One-Click`, no antiforgery; stops the scope (all marketing for an unknown kind); 200, or 400 for a missing value or bad token |

"Stop all marketing" records `ConsentChange { OptedOut = true, Purpose = Marketing, Source = "unsubscribe-link" }` on the `Email` channel through `IConsentService.RecordAsync`. Every source hears it: the address opt-outs keep it, Customers turns **Accepts marketing** off on every customer with the address, Mailing Lists unsubscribes every list. A contact's **Do not email** is not set.

The page accepts the one-click `POST`, but Orchard Core's `MailMessage` can't carry `List-Unsubscribe` headers: only the Email Messaging Channel's addresses that send over their own SMTP server add them (campaigns and broadcasts). Other senders put the link in the body.

## Address Opt-outs

`ConsentAddressOptOut` (`Channel`, `Address`, `Purpose`, `Source`, `OptedOutUtc`, index `ConsentAddressOptOutIndex`) keeps only opt-outs **with a purpose**; an every-purpose opt-out of an address no contact holds stays in the CRM's address opt-outs. Addresses are normalized by `ConsentAddresses.Normalize(channel, address)` (e-mail lower case, phone E.164). `IConsentAddressOptOutStore` (`CrestApps.OrchardCore.Consent.Core.Services`) has `ExistsAsync`, `ListAsync`, `SaveAsync`, `DeleteAsync` and `PageAsync`; record changes through `IConsentService.RecordAsync` so every source hears them.

`ConsentAddressOptOutPersonalDataContributor` exports a person's opt-outs and **keeps them on erasure**, so the objection is still honored (GDPR Article 21(3) and 17(3)); the record holds only the address, purpose, source and time.

## Recipes and Deployment

The `ConsentAddressOptOuts` step (entries `OptOuts`) adds opt-outs matched by channel, address and purpose; each needs `Channel`, `Address` and `Purpose`, `OptedOutUtc` defaults to the import time. Records are written as they are, without asking the other sources.

```json
{
  "steps": [
    {
      "name": "ConsentAddressOptOuts",
      "OptOuts": [
        {
          "Channel": "Email",
          "Address": "john.smith@contoso.com",
          "Purpose": "Marketing",
          "Source": "unsubscribe-link",
          "OptedOutUtc": "2026-11-22T10:00:00Z"
        }
      ]
    }
  ]
}
```

The deployment step **Address opt-outs** (`ConsentAddressOptOutsDeploymentStep`, category Communication) exports every address opt-out a page at a time. They are personal data.

## Extension Points

| Contract | Register with | For |
|---|---|---|
| `IUnsubscribeScopeHandler` (`Kind`, `StopsAllMarketing` default `false`, `GetTitleAsync(scope)` returning `null` when it no longer exists, `UnsubscribeAsync(ticket)` safe to call twice) | `services.AddUnsubscribeScope<T>()` | A "stop only this" kind on the page |
| `IEmailPreferenceSource` (`ListAsync(address)` returning `EmailPreferenceChoice` items, `SetAsync(address, scope, on)` returning `EmailPreferenceChange.Unchanged`, `Changed`, `ConfirmationSent` or `Refused`) | `services.AddEmailPreferenceSource<T>()` | Switches in **Your Subscriptions** |
| `IConsentSource` (`Name`, `HasOptedOutAsync`, optional `GetAnswerAsync`, `RecordAsync`) | `services.AddConsentSource<T>()` (`Consent.Core`) | A place consent is kept; follow the purpose rules |
| `IUnsubscribeLinks` | provided (`AddUnsubscribeLinks`) | Create and read links |

### Send Marketing E-mail From Your Module

```csharp
using System.Text.Encodings.Web;
using CrestApps.OrchardCore.Consent;
using CrestApps.OrchardCore.Consent.Unsubscribe;
using OrchardCore.Email;

namespace MyCompany.OrchardCore.Webinars;

public sealed class WebinarAnnouncementSender
{
    private readonly IConsentService _consentService;
    private readonly IUnsubscribeLinks _unsubscribeLinks;
    private readonly IEmailService _emailService;

    public WebinarAnnouncementSender(IConsentService consentService, IUnsubscribeLinks unsubscribeLinks, IEmailService emailService)
    {
        _consentService = consentService;
        _unsubscribeLinks = unsubscribeLinks;
        _emailService = emailService;
    }

    public async Task<bool> SendAsync(string email, string subject, string html, CancellationToken cancellationToken = default)
    {
        // Honor "stop all marketing" and every-purpose opt-outs of the address.
        var consent = await _consentService.GetAsync(new ConsentQuery
        {
            Channel = ConsentChannels.Email,
            Address = email,
            Purpose = ConsentPurposes.Marketing,
        }, cancellationToken);

        // A source that couldn't answer makes the status unknown; don't market to it.
        if (consent.HasOptedOut || consent.IsUnknown)
        {
            return false;
        }

        // Null without a base URL: never send marketing without a working link.
        var unsubscribeUrl = await _unsubscribeLinks.CreateUrlAsync(email, UnsubscribeScope.AllMarketing, cancellationToken);

        if (unsubscribeUrl is null)
        {
            return false;
        }

        var link = HtmlEncoder.Default.Encode(unsubscribeUrl);
        var result = await _emailService.SendAsync(new MailMessage
        {
            To = email,
            Subject = subject,
            HtmlBody = $"{html}<p><a href=\"{link}\">Unsubscribe or change your e-mail preferences</a></p>",
        }, cancellationToken: cancellationToken);

        return result.Succeeded;
    }
}
```

This suits a few sends. Orchard Core's `MailMessage` can't carry `List-Unsubscribe` headers, so bulk mail goes through the Outreach engine with the Email Messaging Channel's `Messaging` sender (see the reference below), which adds the one-click headers from an address with its own SMTP server.

Declare the dependency so the page and the links exist:

```csharp
using CrestApps.OrchardCore.Consent;
using OrchardCore.Modules.Manifest;

[assembly: Module(Name = "Webinars", Author = "My Company", Version = "1.0.0")]

[assembly: Feature(
    Id = "MyCompany.OrchardCore.Webinars",
    Name = "Webinars",
    Dependencies =
    [
        ConsentConstants.Features.Consent,
        "OrchardCore.Email",
    ]
)]
```

To let a link stop only one webinar series, add a scope handler, and optionally a preference source: see [sending marketing e-mail](references/sending-marketing-email.md), which also shows overriding the page in a theme.

## Theme the Page

The page is the MVC view `EmailPreferences/Index` of the module. Override it in a theme at `Views/CrestApps.OrchardCore.Consent/EmailPreferences/Index.cshtml` with `@model CrestApps.OrchardCore.Consent.ViewModels.EmailPreferencesViewModel` (`Token`, `IsValid`, `Email`, `ScopeTitle`, `IsAllMarketing`, `CanUnsubscribeScope`, `ScopeStopsAllMarketing`, `Unsubscribed`, `StoppedAllMarketing`, `Choices`, `Saved`, `ConfirmationsSent`, `Refused`). Post the buttons to the route names `ConsentEmailPreferencesUpdate` and `ConsentEmailPreferencesSave` with `asp-route-token`, keep the form tag helpers (they add the antiforgery token), and keep the page changing nothing on `GET`. The controller's route-name constants are internal, so a theme writes the names as strings.

## Troubleshooting

| Symptom | Check |
|---|---|
| E-mails go out without a link, or senders refuse to send | Set the site's **Base URL**; `CreateUrlAsync` returns `null` without it |
| *This link doesn't work any more* | The token is older than 400 days, altered, or from another tenant |
| A person who stopped marketing still gets order notices | Expected: a purpose opt-out stops only marketing |
| A contact marked **Do not email** still joined a mailing list | The flag is on the contact, not the address; only an every-purpose address opt-out refuses a sign-up |
| Mail apps show no unsubscribe button | Orchard Core's e-mail service can't add `List-Unsubscribe`; send bulk mail from an Email Messaging Channel address with its own SMTP server |
| The page shows **Stop All Marketing E-mail** only | The link's list was deleted (`GetTitleAsync` returned `null`) |

Related skills: `orchardcore-mailing-lists`, `orchardcore-marketing`, `orchardcore-omnichannel-messaging`, `orchardcore-omnichannel-management` (consent service), `orchardcore-outreach`, `orchardcore-customers`, `orchardcore-email`, `orchardcore-theming`.
