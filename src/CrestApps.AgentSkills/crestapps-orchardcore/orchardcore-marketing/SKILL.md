---
name: orchardcore-marketing
description: Skill for the CrestApps Orchard Core Marketing commerce module and how it works with checkout coupons and discounts. Covers CustomerPurchases kept per customer from paid and refunded orders, the purchases backfill, Segment rules by orders, spend, recency and country, Liquid email Campaigns sent through the Outreach engine to customers who accept marketing, scheduled sending, test sends, the protected one-click unsubscribe link, the MarketingSegments and MarketingCampaigns recipe and deployment steps, and pairing campaigns with Checkout coupons limited per customer or generated codes. Use this skill when requests mention Orchard Core email marketing, customer segments, lapsed buyers, marketing campaigns, unsubscribe links, AcceptsMarketing, or promotion codes sent to customers. Strong matches include CrestApps.OrchardCore.Marketing, CustomerPurchases, Segment, SegmentRules, Campaign, CampaignService, UnsubscribeController, MarketingBackgroundTask and ManageMarketing.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core Marketing - Prompt Templates

## Email the Store's Customers

You are an Orchard Core expert. Generate accurate setup and extension guidance for the CrestApps Marketing module, which keeps what each customer has bought, groups customers into segments, and sends Liquid email campaigns to a segment's customers who accept marketing or to a mailing list's members.

### Guidelines

- Install `CrestApps.OrchardCore.Marketing` (or the `CrestApps.OrchardCore.Cms.Core.Targets` bundle) in the web/startup project.
- Enable `CrestApps.OrchardCore.Marketing`. It depends on Commerce, Customers, Orders, the Email Messaging Channel (`CrestApps.OrchardCore.Omnichannel.Messaging.Email`), E-mail Preferences (`CrestApps.OrchardCore.Consent`), Outreach, `OrchardCore.Liquid` and CrestApps Resources (see `orchardcore-customers` for `Customer.AcceptsMarketing`).
- Add a business email address under **Interaction center > Management > Omnichannel addresses**, sending through **The address's own SMTP server**, and set the site's **Base URL**. A campaign is sent from that address. An address that sends through the site's **Email** settings can't add the one-click `List-Unsubscribe` header, so campaigns from it are refused (see `orchardcore-omnichannel-messaging`).
- Only customers who are `Active`, accept marketing and have an email are sent to. Do not bypass this in custom code.
- Coupons and discounts are not part of this module. They are the Checkout coupon catalog (**Commerce > Coupons**, feature `CrestApps.OrchardCore.Checkout`); see `orchardcore-checkout`. Campaigns carry their codes.
- Orders and carts are covered by `orchardcore-orders` and `orchardcore-carts`; the shared Commerce menu and storefront account by `orchardcore-commerce`; mailing lists by `orchardcore-mailing-lists`; unsubscribe links and consent purposes by `orchardcore-consent`.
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
| Unsubscribe | The site's e-mail preferences page (see `orchardcore-consent`); the old `marketing/unsubscribe?token=` links keep working |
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

`Campaign` holds `Name`, `AudienceKind` (`Segment`, also when empty, or `MailingList`), `SegmentId` or `MailingListId`, `SenderAddress` (**Send from**), `Subject` and `Body` (Liquid), `Status` (`Draft`, `Scheduled`, `Sending`, `Sent`, `Canceled`), `ScheduledUtc`, the `Cursor`, and `Sent`, `Queued`, `Skipped` and `Failed` counts.

Liquid values:

| Value | Content |
|---|---|
| `Customer` | `CampaignCustomer`: `FirstName`, `LastName`, `Name`, `Email`, `OrderCount`, `TotalSpent`, `LastOrderUtc` |
| `Recipient` | `Name` and `Email`, for both audiences. For a mailing list member, `Customer` holds only the name they gave and the address |
| `StoreName` | The site's name |
| `UnsubscribeUrl` | The address's link to the e-mail preferences page. One is appended when the body has none |

```liquid
<p>Hi {{ Recipient.Name | default: "there" }},</p>
<p>It has been a while since your last order at {{ StoreName }}.
Use <strong>COMEBACK15</strong> for 15% off your next order.</p>
<p><a href="{{ UnsubscribeUrl }}">Unsubscribe or change your e-mail preferences</a></p>
```

The editor's **Email** card uses the shared e-mail HTML editor with a live preview for a made-up recipient, and **Send a test**.

Campaigns are sent by the Outreach engine as bulk mail of the Email Messaging Channel, so the address's limits, warm-up, pauses and suppression list apply.

- `MarketingBackgroundTask` starts a scheduled campaign when `ScheduledUtc` passes, and `CampaignService.StartSendingAsync` hands it to the engine as a run (`Campaign.OutreachRunId`).
- **To a segment**, the `MarketingSegment` audience source pages 50 customers at a time and skips customers who aren't `Active`, don't accept marketing or have no email. **To a mailing list** (with `CrestApps.OrchardCore.MailingLists` on), **Send to** offers **The members of a mailing list**; it goes to the subscribed members as each batch goes out, and the unsubscribe link stops that list. Only people with **Manage mailing lists** can send to one.
- Consent is asked on `Email` for the `Marketing` purpose before each email, so an unsubscribe recorded mid-run stops it.
- The HTML goes out as written, with no signature. An email the address's limits hold back counts in `Queued` and shows as waiting to go out.
- The campaign is `Sent` when the run completes, or `Canceled` when a batch keeps failing. Until the business has an email address, `CanSendAsync` is false and the editor says so.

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
        { "ItemId": "4cp00000000000000000000001", "Name": "Win back", "AudienceKind": "Segment", "SegmentId": "4sg00000000000000000000001", "SenderAddress": "news@contoso.com", "Subject": "We miss you", "Body": "Come back for 10% off." }
      ]
    }
  ]
}
```

For a mailing list set `"AudienceKind": "MailingList"` and `"MailingListId"`. It imports only while Mailing Lists is on and the list exists.

## Unsubscribing

A campaign's link opens `email-preferences?token=...` with the `AllMarketing` scope, or the list's scope for a campaign to a mailing list. Unsubscribing records an `Email` opt-out with the `Marketing` purpose for the address: every customer holding it stops accepting marketing, and it leaves every mailing list. Order emails still go out. Links sent before (`marketing/unsubscribe?token=`) work until their 400 days end.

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

## AI Tools

With Orchard Core AI Agent (`CrestApps.OrchardCore.AI.Agent`) on, these tools can be ticked on an AI profile, an agent or a chat interaction, and the ones that ask for no approval on the MCP server. Each needs the permission of the matching admin action, checked for the person chatting on every call; `*` marks the ones that ask for approval.

- `getMarketingSegment`, `sendMarketingCampaignTest`*, `sendMarketingCampaign`*, `cancelMarketingCampaign`

The ready-made `marketing-agent` agent uses them, and a role needs **Access AI agent - *agent name*** to reach it in a chat.

See `orchardcore-ai-tools` and `orchardcore-ai-agent`.

## Troubleshooting

| Symptom | Check |
|---|---|
| The editor says no campaign can be sent | Add an e-mail address with the **Email** capability under **Interaction Center > Management > Omnichannel addresses** |
| **Send** is refused, or a scheduled campaign went back to a draft | The **Send from** address sends through the site's **Email** settings and can't add `List-Unsubscribe`; use its own SMTP server |
| Campaign ends `Canceled` | Set the site **Base URL**; check the outreach run |
| Campaign stays **Sending** with e-mails **waiting to go out** | The address's sending limits, warm-up or a pause hold them in the messaging outbox |
| Segment counts zero | Purchases are still backfilling (200 orders a minute), or no customer matches every rule |
| Many customers skipped | They are not `Active`, do not accept marketing, have no email, or stopped all marketing on the e-mail preferences page |
| Unsubscribe link fails | The token is older than 400 days, or the link was altered |
| **Send to** offers no mailing list | Mailing Lists is off, the list is disabled, or the user lacks **Manage mailing lists** |
| A code in the campaign is refused | Check the coupon's dates, limits, scope and currency in **Commerce > Coupons** |
