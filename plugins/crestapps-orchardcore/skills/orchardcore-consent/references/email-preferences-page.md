# The E-mail Preferences Page, Links and Address Opt-outs

The details behind `orchardcore-consent`: who uses the page, what a link holds, what each request does and what is kept for an address.

## Features That Use It

| Depends on E-mail Preferences | How it uses it |
|---|---|
| Email Messaging Channel (`CrestApps.OrchardCore.Omnichannel.Messaging.Email`) | Bulk mail (broadcasts and outreach e-mail, when the address has **Add an unsubscribe link to bulk and campaign email**) links to the page with its `AllEmail` scope (`EmailUnsubscribeScopeHandler`, `StopsAllMarketing = true`): stops all e-mail and marks every contact holding the address **Do not email**. A message with its own `MessagingOutboundMessage.UnsubscribeUrl` (a campaign) keeps that link. No unsubscribe page of its own |
| Marketing (`CrestApps.OrchardCore.Marketing`) | Campaign links use `AllMarketing`, or the list's scope for a campaign to a mailing list; runs set `OutreachRun.ConsentPurpose = Marketing` |
| Mailing Lists (`CrestApps.OrchardCore.MailingLists`) | `MailingList:{listId}` links (`MailingListUnsubscribeScopeHandler`), the **Your subscriptions** choices (`MailingListEmailPreferenceSource`), and the `mailing-lists` consent source that unsubscribes every list on a marketing opt-out |
| Outreach runs (`CrestApps.OrchardCore.Outreach`) | `OutreachRun.ConsentPurpose` (with `ConsentChannel`, `ConsentContactKind`) for the engine's consent check; `OutreachConstants.UnsubscribeScopeKindProperty` and `UnsubscribeScopeIdProperty` name the link's scope for a sender that adds one |

A site upgraded with the Email Messaging Channel or Marketing on gets E-mail Preferences turned on once by a migration.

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
| `GET email-preferences?token=` | `ConsentEmailPreferences` | Shows the page and changes nothing, so mail scanners unsubscribe nobody. A scope link shows **Unsubscribe** and **Stop all marketing e-mail**; an all-marketing link, or a scope with `StopsAllMarketing`, shows one **Unsubscribe**. A bad or expired token shows *This link doesn't work any more* |
| `POST email-preferences/update?token=` | `ConsentEmailPreferencesUpdate` | The buttons (antiforgery): `stopAll=false` stops the scope, `stopAll=true` also stops all marketing |
| `POST email-preferences/save?token=` | `ConsentEmailPreferencesSave` | **Save preferences** of **Your subscriptions** (antiforgery): the switches that are on post as `on` values `{Kind}:{Id}`; each `IEmailPreferenceSource` turns its choices on or off |
| `POST email-preferences?token=` | | RFC 8058 one-click: form value `List-Unsubscribe=One-Click`, no antiforgery; stops the scope (all marketing for an unknown kind); 200, or 400 for a missing value or bad token |

"Stop all marketing" records `ConsentChange { OptedOut = true, Purpose = Marketing, Source = "unsubscribe-link" }` on the `Email` channel through `IConsentService.RecordAsync`. Every source hears it: the address opt-outs keep it, Customers turns **Accepts marketing** off on every customer with the address, Mailing Lists unsubscribes every list. A contact's **Do not email** is not set.

The page accepts the one-click `POST`, but Orchard Core's `MailMessage` can't carry `List-Unsubscribe` headers: only the Email Messaging Channel's addresses that send over their own SMTP server add them (campaigns and broadcasts). Other senders put the link in the body.

## Address Opt-outs

`ConsentAddressOptOut` (`Channel`, `Address`, `Purpose`, `Source`, `OptedOutUtc`, index `ConsentAddressOptOutIndex`) keeps only opt-outs **with a purpose**; an every-purpose opt-out of an address no contact holds stays in the CRM's address opt-outs. Addresses are normalized by `ConsentAddresses.Normalize(channel, address)` (e-mail lower case, phone E.164). `IConsentAddressOptOutStore` (`CrestApps.OrchardCore.Consent.Core.Services`) has `ExistsAsync`, `ListAsync`, `SaveAsync`, `DeleteAsync` and `PageAsync`; record changes through `IConsentService.RecordAsync` so every source hears them.

`ConsentAddressOptOutPersonalDataContributor` exports a person's opt-outs and **keeps them on erasure**, so the objection is still honored (GDPR Article 21(3) and 17(3)); the record holds only the address, purpose, source and time.
