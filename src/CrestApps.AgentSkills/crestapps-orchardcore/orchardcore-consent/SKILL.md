---
name: orchardcore-consent
description: Skill for the CrestApps Orchard Core Consent building block (CrestApps.OrchardCore.Consent, the E-mail Preferences feature). Covers IConsentService questions and changes, consent purposes such as Marketing, IConsentSource and the shipped sources, address opt-outs, the e-mail preferences page with its Your subscriptions choices, signed unsubscribe links and the RFC 8058 one-click POST, IUnsubscribeLinks, IUnsubscribeScopeHandler, IEmailPreferenceSource, the ConsentAddressOptOuts recipe and deployment step, and what a privacy erasure keeps. Use this skill when requests mention unsubscribe links, an email preferences page, opt-outs, stopping all marketing, List-Unsubscribe, do-not-email rules, or asking whether a person may be contacted on a channel. Strong matches include ConsentQuery, ConsentChange, ConsentPurposes, UnsubscribeScope, AddUnsubscribeScope, AddEmailPreferenceSource, AddConsentSource and ConsentAddressOptOut.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Consent and E-mail Preferences

## May This Person Be Contacted?

You are an Orchard Core expert. Generate accurate code and recipes for the CrestApps Consent building block. `IConsentService` answers whether a person may be contacted on a channel for a purpose, by asking every `IConsentSource`, and records each opt-out and opt-in with every source. The E-mail Preferences feature adds one unsubscribe page for the whole site.

### Guidelines

- Ask `IConsentService` before every send, dial or campaign, and name the purpose. Marketing e-mail uses `ConsentPurposes.Marketing`.
- An opt-out **with** a purpose blocks questions for that purpose only. An opt-out **without** a purpose blocks every question. A question without a purpose asks only whether every purpose is blocked.
- Put an unsubscribe link from `IUnsubscribeLinks` in every marketing e-mail. Don't build your own unsubscribe page or token.
- Set the site's base URL. Without it `CreateUrlAsync` returns `null`.
- A link is a key to the person's preferences: never log it or show it to anyone else.
- Never delete an opt-out to "clean up" an erased person: it is what honors their objection.
- All recipe JSON must be wrapped in `{ "steps": [...] }`.
- All C# classes must use the `sealed` modifier, except View Models.

### Feature

| Feature | ID | Depends on |
|---|---|---|
| E-mail Preferences (dependency only) | `CrestApps.OrchardCore.Consent` | Nothing. Mailing Lists, Marketing and the Email Messaging Channel turn it on |

Contracts are in `CrestApps.OrchardCore.Consent.Abstractions` (namespaces `CrestApps.OrchardCore.Consent` and `CrestApps.OrchardCore.Consent.Unsubscribe`); `AddConsentSource<T>()` is in `CrestApps.OrchardCore.Consent.Core`. The feature has no admin menu, permissions or settings.

## Asking and Recording

```csharp
var status = await consentService.GetAsync(new ConsentQuery
{
    Channel = "Email",
    Address = "john.smith@contoso.com",
    Purpose = ConsentPurposes.Marketing,
}, cancellationToken);

if (status.HasOptedOut)
{
    // status.Source names the source that reported it. Don't send.
    return;
}

// When the person stops marketing:
await consentService.RecordAsync("Email", "john.smith@contoso.com", new ConsentChange
{
    OptedOut = true,
    Purpose = ConsentPurposes.Marketing,
    Source = "contoso-preferences",
}, cancellationToken);
```

`status.IsUnknown` is true when nobody reported an opt-out but a source (`UnknownSources`) couldn't answer; treat it as a reason to wait.

| Source | Keeps |
|---|---|
| `contact-preferences` (Omnichannel) | A CRM contact's **Do not call**, **Do not text** and **Do not email** flags, for every purpose. It records only changes without a purpose |
| `customer-marketing` (Customers) | A customer's **Accepts marketing**, for the Marketing purpose |
| `address-opt-outs` (this module) | One opt-out per channel, address and purpose, for anyone, also people with no record |
| `do-not-call-lists` | The site's do-not-call lists, phone only |
| `mailing-lists` (Mailing Lists) | Nothing; a marketing or every-purpose e-mail opt-out unsubscribes the address from every list |
| `email-suppression-list` (Email Messaging Channel) | Hard bounces, repeated soft bounces and complaints, read only |
| `survey-invitations` (Surveys) | Opt-outs of survey invitations |

Ticking **Do not email** in a contact's editor sets the flag directly, without the consent service, so mailing lists don't hear it.

## The E-mail Preferences Page

`email-preferences?token=...` is anonymous: the signed token (400 days) is the authorization.

| Request | Does |
|---|---|
| `GET email-preferences?token=` | Shows the page and changes nothing, so mail scanners unsubscribe nobody |
| `POST email-preferences/update?token=` | **Unsubscribe** (the link's scope), or **Stop all marketing e-mail** |
| `POST email-preferences/save?token=` | **Save preferences** for the switches under **Your subscriptions** |
| `POST email-preferences?token=` | The one-click unsubscribe (`List-Unsubscribe=One-Click`), no antiforgery token |

The route names, the token and the address opt-outs are in [the e-mail preferences page](references/email-preferences-page.md). Themes override the view `EmailPreferences/Index` (see [sending marketing e-mail](references/sending-marketing-email.md#override-the-page-in-a-theme)). E-mail sent through Orchard Core's e-mail service carries the link in the body only, because its `MailMessage` can't set the `List-Unsubscribe` headers.

| Scope kind | Id | Stops |
|---|---|---|
| `AllMarketing` (`UnsubscribeScope.AllMarketing`) | Empty | All marketing e-mail |
| `MailingList` | The list's ID | One mailing list |
| `AllEmail` | | Every e-mail of the Email Messaging Channel, and marks the contacts **Do not email** |

A link whose kind no enabled feature handles stops all marketing.

## Extension Points

| Contract | Register with | Use |
|---|---|---|
| `IUnsubscribeScopeHandler` | `services.AddUnsubscribeScope<T>()` | One thing a link can stop |
| `IEmailPreferenceSource` | `services.AddEmailPreferenceSource<T>()` | Choices under **Your subscriptions** |
| `IConsentSource` | `services.AddConsentSource<T>()` | A place consent is kept |

```csharp
public sealed class WebinarUnsubscribeScopeHandler : IUnsubscribeScopeHandler
{
    private readonly IWebinarStore _webinars;

    public WebinarUnsubscribeScopeHandler(IWebinarStore webinars)
    {
        _webinars = webinars;
    }

    public string Kind => "Webinar";

    // Null when the webinar no longer exists.
    public async Task<string> GetTitleAsync(UnsubscribeScope scope, CancellationToken cancellationToken = default)
        => (await _webinars.FindByIdAsync(scope.Id, cancellationToken))?.Title;

    // A link can be used twice, so this must be safe to repeat.
    public Task UnsubscribeAsync(UnsubscribeTicket ticket, CancellationToken cancellationToken = default)
        => _webinars.StopRemindersAsync(ticket.Scope.Id, ticket.Address, cancellationToken);
}

// Startup of a feature that depends on ConsentConstants.Features.Consent:
services.AddUnsubscribeScope<WebinarUnsubscribeScopeHandler>();

// When sending:
var url = await unsubscribeLinks.CreateUrlAsync(attendee.Email, new UnsubscribeScope { Kind = "Webinar", Id = webinar.Id });
```

[Sending marketing e-mail](references/sending-marketing-email.md) has a complete sender, a preference source and bulk sends through Outreach.

Return `true` from `StopsAllMarketing` when the scope stops every e-mail, so the page doesn't also offer **Stop all marketing e-mail**.

## Recipe and Deployment

The `ConsentAddressOptOuts` step adds opt-outs matched by channel, address and purpose, all required. The deployment step **Address opt-outs** exports them; they are personal data.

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

A personal data export includes the opt-outs, and an erasure keeps them on purpose.

## Troubleshooting

- **No unsubscribe link in an e-mail**: the site has no base URL, or the address is empty.
- **Marketing still goes out after an opt-out**: the sender asked without `Purpose = ConsentPurposes.Marketing`.
- **A customer stopped marketing but gets order e-mail**: expected; a marketing opt-out doesn't stop what the person asked for.
- **The feature isn't in the features list**: it is dependency only; enable Mailing Lists or Marketing.

See `orchardcore-mailing-lists`, `orchardcore-marketing`, `orchardcore-outreach` and `orchardcore-omnichannel-messaging`.
