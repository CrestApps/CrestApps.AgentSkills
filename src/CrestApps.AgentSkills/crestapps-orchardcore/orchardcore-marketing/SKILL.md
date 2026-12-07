---
name: orchardcore-marketing
description: Skill for the CrestApps Orchard Core Marketing commerce module and how it works with checkout coupons. Covers CustomerPurchases from paid and refunded orders, Segment rules by orders, spend, recency and country, Liquid email Campaigns to a segment or a mailing list, sent through Outreach and the Email Messaging Channel from a business address, the EmailHtmlEditor live preview, scheduled and test sends, unsubscribe links to the e-mail preferences page with the Marketing purpose, the MarketingSegments and MarketingCampaigns steps, and pairing campaigns with Checkout coupons. Use this skill when requests mention Orchard Core email marketing, customer segments, lapsed buyers, marketing campaigns, newsletters to a mailing list, unsubscribe links, AcceptsMarketing, or promotion codes sent to customers. Strong matches include CrestApps.OrchardCore.Marketing, CustomerPurchases, Segment, SegmentRules, Campaign, CampaignService, CreateUnsubscribeUrlAsync, MarketingBackgroundTask and ManageMarketing.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core Marketing - Prompt Templates

## Email the Store's Customers

You are an Orchard Core expert. Generate accurate setup and extension guidance for the CrestApps Marketing module, which keeps what each customer has bought, groups customers into segments, and sends Liquid email campaigns to a segment's customers who accept marketing, or to a mailing list's subscribed members.

### Guidelines

- Install `CrestApps.OrchardCore.Marketing` (or the `CrestApps.OrchardCore.Cms.Core.Targets` bundle) in the web/startup project.
- Enable `CrestApps.OrchardCore.Marketing`. It depends on Commerce (`CrestApps.OrchardCore.Commerce`), E-mail Preferences (`CrestApps.OrchardCore.Consent`), Customers (`CrestApps.OrchardCore.Customers`), the Email Messaging Channel (`CrestApps.OrchardCore.Omnichannel.Messaging.Email`), Orders (`CrestApps.OrchardCore.Orders`), `OrchardCore.Liquid`, Outreach (`CrestApps.OrchardCore.Outreach`) and CrestApps Resources. It no longer depends on Orchard Core Email directly. A site upgraded with Marketing on gets the new dependencies turned on once by a migration (see `orchardcore-customers` for `Customer.AcceptsMarketing`).
- Campaigns are sent from one of the business's e-mail addresses of the Email Messaging Channel (**Interaction Center > Management > Omnichannel Addresses**, an **Email address** with the **Email** capability). Use an address that sends through **The address's own SMTP server** (or another transport that sets headers): an address that sends through the site's **Email** settings can't add the one-click `List-Unsubscribe` header, and campaigns from it are refused. See `orchardcore-omnichannel-messaging`.
- Set the site's **Base URL**. Unsubscribe links need it; without it a campaign batch fails and is retried, and the run fails if it is still missing.
- Only customers who are `Active`, accept marketing and have an email are sent to, and the engine asks consent for the `Marketing` purpose before each e-mail. Do not bypass this in custom code.
- Coupons and discounts are not part of this module. They are the Checkout coupon catalog (**Commerce > Coupons**, feature `CrestApps.OrchardCore.Checkout`); see `orchardcore-checkout`. Campaigns carry their codes.
- Orders and carts are covered by `orchardcore-orders` and `orchardcore-carts`; the shared Commerce menu and storefront account by `orchardcore-commerce`; mailing lists by `orchardcore-mailing-lists`; unsubscribe links and consent purposes by `orchardcore-email-preferences`.
- All recipe JSON must be wrapped in `{ "steps": [...] }`.
- All C# classes must use the `sealed` modifier, except View Models.

### Feature and Services

| Item | Value |
|---|---|
| Feature ID | `CrestApps.OrchardCore.Marketing` |
| YesSql collection | `Marketing` |
| Records | `CustomerPurchases` (`CustomerPurchasesIndex`), `Segment` (`SegmentIndex`), `Campaign` (`CampaignIndex`), `PurchasesBackfill` |
| Stores | `ICustomerPurchasesStore`, `ISegmentStore`, `ICampaignStore` |
| Services | `CustomerPurchasesService` (`RecordAsync`, `BackfillAsync`), `CampaignService` (`CanSendAsync`, `ListSenderAddressesAsync`, `FindSenderAddressAsync`, `BulkSendProblemAsync`, `CreateUnsubscribeUrlAsync`, `GetUnsubscribeScope`, `RenderAsync`, `RenderPreviewAsync`, `SendTestAsync`, `StartSendingAsync`, `QueueSendAsync`, `CancelAsync`, `CountAsync`), `CampaignProgressReader` |
| Order seam filled | `IOrderEventHandler` (`CustomerPurchasesOrderHandler`) |
| Background task | `MarketingBackgroundTask` (every minute) |
| Unsubscribe | The site's e-mail preferences page, `email-preferences?token=` (E-mail Preferences). The older `marketing/unsubscribe?token=` (`UnsubscribeController`, route `MarketingUnsubscribe`) only serves links already sent |
| Preview | `POST marketing/campaigns/Preview` (`CampaignsAdminController.Preview`) for the editor's live preview |
| Permission | `ManageMarketing` (Administrator, Store manager, Marketing) |
| Admin | **Commerce > Segments** (`marketing/segments`), **Commerce > Campaigns** (`marketing/campaigns`) on the `AdminList` standard |

### Enable the Feature

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.Customers",
        "CrestApps.OrchardCore.Orders",
        "CrestApps.OrchardCore.Omnichannel.Messaging.Email",
        "CrestApps.OrchardCore.Marketing"
      ],
      "disable": []
    }
  ]
}
```

## Customers' Purchases

`CustomerPurchases` (its id is the customer's) holds `OrderCount`, `TotalSpent` (paid orders less refunds, in the store currency, converted with `IShopperCurrency`), `FirstOrderUtc`, `LastOrderUtc`, `Country` (the last order's billing or shipping country), and `OrderIds` and `RefundIds` that make recording idempotent.

- `CustomerPurchasesOrderHandler` calls `CustomerPurchasesService.RecordAsync` when an order is paid or refunded.
- `MarketingBackgroundTask` backfills orders paid before the feature was enabled, 200 per run, newest first, tracking progress in `PurchasesBackfill`.

## Segments

`Segment` has a `Name`, `Description` and `SegmentRules`. Every rule given must hold, on customers with at least one order.

| Rule | Meaning |
|---|---|
| `MinOrders`, `MaxOrders` | Order count range |
| `MinSpent`, `MaxSpent` | Lifetime spend range in the store currency |
| `LastOrderAtLeastDaysAgo` | Lapsed buyers |
| `LastOrderWithinDays` | Recent buyers |
| `FirstOrderWithinDays` | New customers |
| `Country` | Last order's country |

`ICustomerPurchasesStore.ListAsync(rules, utcNow, afterId, take)` pages a segment by document id, so customers added while a campaign sends come after the cursor. `CountAsync` counts a segment; the segment editor shows its customers and how many accept marketing (up to 10,000).

## Campaigns

`Campaign` holds `Name`, `AudienceKind` (`Segment`, also when empty, or `MailingList`), `SegmentId` or `MailingListId`, `SenderAddress` (the business's e-mail address it is sent from), `Subject` and `Body` (Liquid HTML), `Status` (`Draft`, `Scheduled`, `Sending`, `Sent`, `Canceled`), `ScheduledUtc`, `StartedUtc`, `CompletedUtc`, the `Cursor`, and `Sent`, `Queued`, `Skipped` and `Failed` counts.

Liquid values:

| Value | Content |
|---|---|
| `Customer` | `CampaignCustomer`: `FirstName`, `LastName`, `Name`, `Email`, `OrderCount`, `TotalSpent`, `LastOrderUtc`. For a mailing list member, only the name the member gave and the address |
| `Recipient` | `CampaignRecipient`: `Name` and `Email` of the person the e-mail goes to, for both audiences |
| `StoreName` | The site's name |
| `UnsubscribeUrl` | The recipient's link to the e-mail preferences page. One is appended when the body has none |

```liquid
<p>Hi {{ Recipient.Name | default: "there" }},</p>
<p>It has been a while since your last order at {{ StoreName }}.
Use <strong>COMEBACK15</strong> for 15% off your next order.</p>
<p><a href="{{ UnsubscribeUrl }}">Unsubscribe or change your e-mail preferences</a></p>
```

Campaigns are sent by the Outreach engine. `MarketingBackgroundTask` starts a scheduled campaign when `ScheduledUtc` passes, and `CampaignService.StartSendingAsync` hands it to the engine as an outreach run (`Campaign.OutreachRunId`) with the `Messaging` sender, `Channel = Email`, the campaign's `SenderAddress`, `ConsentChannel = Email` and `ConsentPurpose = Marketing` (`OutreachRun.ConsentPurpose`), so an address's "stop all marketing" skips the customer even when the customer record still accepts marketing.

- **To a segment**: the `MarketingSegment` audience source pages the segment 50 customers at a time from the cursor, skipping customers who are not `Active`, do not accept marketing or have no email.
- **To a mailing list** (Mailing Lists on): the editor's **Audience** card shows **Send to** (**The customers of a segment** or **The members of a mailing list**) and a **Mailing list** select of enabled lists. The run uses the `MailingList` audience source with the list in `MailingListId`; each e-mail's link has the list's scope (`CampaignService.GetUnsubscribeScope`), so it unsubscribes that list. Choosing a list needs **Manage mailing lists**.
- **Sending**: the `MarketingCampaign` renderer renders the Liquid with the recipient's link, and `MessagingOutreachChannelSender` sends each e-mail through `IMessagingConversationService.SendDirectAsync` as a `Broadcast` from the campaign's address. The HTML goes out as written (`MessagingOutboundMessage.HtmlBody`), its text part comes from `EmailHtmlToText`, and the address's sending limits, warm-up, pauses, suppression list and one-click `List-Unsubscribe` header (pointing at the campaign's own link, `MessagingOutboundMessage.UnsubscribeUrl`) apply.
- **Counts**: an e-mail the address's limits hold back counts in `Sent` and `Queued` and waits in the messaging outbox; the campaign shows it as **waiting to go out** and stays **Sending** until the outbox sent or gave up on it (`CampaignProgressReader`). Before a held e-mail goes out, `MessagingHeldBulkMailCheck` drops it when the campaign was canceled or the person stopped marketing or left the list.
- The run's counts and cursor are copied back; the campaign is `Sent` when the run completes, or `Canceled` when a batch keeps failing (for example the **Base URL** was removed). Canceling a campaign stops its run and its waiting e-mails.
- `CanSendAsync` is false until the business has an address with the `Email` capability, and the editor says so. **Send** is refused, and a scheduled campaign goes back to a draft when it starts, when the address can't send bulk mail (`IBulkSendCheck`, `CampaignService.BulkSendProblemAsync`).

**Editor.** **Send from** lists the business's e-mail addresses (`ListSenderAddressesAsync`); a campaign can't be saved without one. The **Email** card edits the body with the shared `EmailHtmlEditor` shape (`orchardcore-crestapps-resources`): Monaco with HTML and Liquid completion and a sandboxed live preview rendered by `CampaignsAdminController.Preview` through `CampaignService.RenderPreviewAsync` for a made-up recipient (Alex Sample, or **Someone who gave no name** with **Preview as**). **Send a Test** shows the test address; the action bar has **Send**, **Save Draft** and **Back to Campaigns**. `SendTestAsync(campaign, to)` sends from the campaign's address with the `[Test] ` subject prefix and returns `CampaignTestResult` (`Sent`, `Queued`, `Failed` with `Error`); the test's link is for the test address, so following it never unsubscribes the sample customer.

With the **Orchard Core AI Agent** feature on, Marketing registers the AI tools `getMarketingSegment`, `sendMarketingCampaignTest`, `sendMarketingCampaign` and `cancelMarketingCampaign`; the send tool refuses an address that can't send bulk mail, as **Send** does (see `orchardcore-ai-tools`).

## Recipes and deployment

The **Marketing segments and campaigns** deployment step (Commerce) writes a `MarketingSegments` step, then a `MarketingCampaigns` step. Both match by `ItemId` and are validated like their editors. A campaign carries `AudienceKind`, `SegmentId` or `MailingListId`, and `SenderAddress`; a campaign to a list imports only while Mailing Lists is on and the list exists, and one whose address the site doesn't have imports as a draft. A recipe never sends email: a campaign is exported without its delivery state, a new campaign always imports as a draft, and a campaign scheduled or sending on the site is left alone.

```json
{
  "steps": [
    {
      "name": "MarketingSegments",
      "Segments": [
        { "ItemId": "4sg00000000000000000000001", "Name": "Lapsed buyers", "Rules": { "MinOrders": 1, "LastOrderAtLeastDaysAgo": 180 } }
      ]
    },
    {
      "name": "MarketingCampaigns",
      "Campaigns": [
        {
          "ItemId": "4cp00000000000000000000001",
          "Name": "Win back",
          "AudienceKind": "Segment",
          "SegmentId": "4sg00000000000000000000001",
          "SenderAddress": "news@contoso.com",
          "Subject": "We miss you",
          "Body": "<p>Come back for 10% off.</p>"
        }
      ]
    }
  ]
}
```

## Unsubscribing

A campaign e-mail's link opens the site's one e-mail preferences page (`email-preferences?token=…`, see `orchardcore-email-preferences`), created with `IUnsubscribeLinks` for the address the e-mail goes to: `CampaignService.CreateUnsubscribeUrlAsync(email)` for all marketing (`UnsubscribeScope.AllMarketing`), or `CreateUnsubscribeUrlAsync(campaign, email)` for the campaign's scope (the list's for a campaign to a mailing list). Both return `null` without a base URL.

- The page's **Unsubscribe** button, or a mail app's one-click `POST`, records an `Email` opt-out with the `Marketing` purpose through `IConsentService`: the address's opt-outs keep it (also for an address no customer holds), Customers turns `AcceptsMarketing` off on every customer with the address, and Mailing Lists unsubscribes the address from every list.
- The `marketing/unsubscribe?token=` links in e-mails already sent keep working until they expire (400 days after they were sent). Their token is the customer id; a `POST` records the customer's opt-out through the consent service with the `Marketing` purpose and needs no form token.

## Upgrading

- `CampaignService.CreateUnsubscribeToken(customerId)` is removed; use `CreateUnsubscribeUrlAsync(email)` (or `CreateUnsubscribeUrlAsync(campaign, email)`).
- `CampaignService.SendTestAsync(campaign, to, unsubscribeUrl, cancellationToken)` is now `SendTestAsync(campaign, to, cancellationToken)` and returns `CampaignTestResult` instead of `bool`; the test's link is for the test address.
- Marketing depends on the Email Messaging Channel, E-mail Preferences, Liquid and Resources instead of Orchard Core Email. Give every campaign a **Send from** address before sending.
- Campaign runs ask consent with `ConsentPurpose = Marketing`.

## Coupons and Discounts for Campaigns

Discount codes come from Checkout's coupon catalog (`orchardcore-checkout`), which applies discounts before tax and spreads them across item lines so each line is taxed on what the buyer pays. Useful pairings with a campaign:

- A shared code with `MaxRedemptionsPerCustomer` 1 and an end date, typed into the campaign body.
- Generated single-use codes (`ICouponStore.GenerateCodesAsync`), exported as CSV from the coupon admin, for one code per recipient.
- A discount link `GET discount/{code}?redirect=/shop` in the body, which stores the code in a cookie and applies it at checkout.
- A coupon limited to one customer with `CustomerEmail` or `CustomerId`.
- A one-time welcome code for each new mailing list subscriber: the **Mailing List Welcome Coupon** feature (`orchardcore-mailing-lists`).

Ship coupons between sites with Checkout's `Coupons` recipe step:

```json
{
  "steps": [
    {
      "name": "Coupons",
      "Coupons": [
        { "Code": "COMEBACK15", "Description": "Lapsed buyer campaign", "Kind": "Percentage", "Percentage": 15, "MaxRedemptionsPerCustomer": 1, "EndsUtc": "2027-03-01T00:00:00Z", "IsEnabled": true }
      ]
    }
  ]
}
```

## Related Modules

- Reports: scheduled report emails (`orchardcore-reports`).
- Product Reviews: review requests to buyers who accept marketing (`orchardcore-reviews`).
- Mailing Lists: subscribers with double opt-in, campaigns to a list (`orchardcore-mailing-lists`).

## Monitoring

`MarketingBackgroundTask` reports on the shared `crestapps.background_task.*` instruments (`CrestApps.OrchardCore.Platform` meter): items `started` and `not_started` per campaign, and `skipped` when the site has no base URL. The sends themselves run through Outreach (`orchardcore-outreach`) and the messaging outbox.

## Troubleshooting

| Symptom | Check |
|---|---|
| The editor says no campaign can be sent | Add an e-mail address with the **Email** capability under **Interaction Center > Management > Omnichannel Addresses** |
| **Send** is refused, or a scheduled campaign went back to a draft | The **Send from** address sends through the site's **Email** settings and can't add `List-Unsubscribe`; use its own SMTP server |
| Campaign ends `Canceled` | Set the site **Base URL**; check the outreach run |
| Campaign stays **Sending** with e-mails **waiting to go out** | The address's sending limits, warm-up or a pause hold them in the messaging outbox |
| Segment counts zero | Purchases are still backfilling (200 orders a minute), or no customer matches every rule |
| Many customers skipped | They are not `Active`, do not accept marketing, have no email, or stopped all marketing on the e-mail preferences page |
| Unsubscribe link fails | The token is older than 400 days, or the link was altered |
| **Send to** offers no mailing list | Mailing Lists is off, the list is disabled, or the user lacks **Manage mailing lists** |
| A code in the campaign is refused | Check the coupon's dates, limits, scope and currency in **Commerce > Coupons** |
