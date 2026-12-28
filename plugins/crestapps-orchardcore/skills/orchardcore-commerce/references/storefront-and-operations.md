# Storefront Shapes and Running a Store

## Storefront shapes

Controller views are thin frames (breadcrumb, heading, account menu) around a named shape. Override the shape with a Razor or Liquid template in the theme, or in **Design > Templates**. A build test fails when a storefront controller renders outside a shape.

| Page | Shapes |
| --- | --- |
| Listings and product pages | Listing and card shapes (see `orchardcore-products`); on product actions `AddToCart`, `GroupedProducts`, `ExternalProductAction`, `ProductCompareToggle`; on the page `ProductBundleContents`, `ProductUpsells`, `ProductRelated`, `ProductRecentlyViewed`; strips `ProductCardStrip` |
| Comparison | `ProductCompare` |
| Cart | `Cart`, `MiniCart`, `CartRecommendations` |
| Checkout | `CheckoutFlow` and step editors such as `CheckoutCoupon`, `CheckoutOrderBump`; `CheckoutThankYou`, `OrderConfirmation`, `OrderConfirmationOffers`; `CheckoutEnded` |
| Account | `AccountOverview`, `AccountDetails`, `AccountAddresses`, `AccountAddressEdit`, `AccountOrders`, `AccountOrder`, `AccountDownloads`, `AccountPaymentMethods`, `AccountSubscriptions`, `AccountTransactions` |
| Guests and links | `OrderLookup`, `OrderLookupSent`, `GuestOrder`, `GuestOrderInvalid`, `DownloadPage`, `TransactionPay`, `TransactionPayInvalid`, `SubscriptionUnavailable` |

The account frame is `CommerceAccountPage` (`Title`, `Content`, `Actions`); override `CommerceAccountPage.cshtml` to change every account page. The account menu shape is `CommerceAccountNavigation`. Both now ship with the Users module's My Account feature (`CrestApps.OrchardCore.Users.Account`), which Commerce Foundation depends on; the shape names are unchanged.

## The store's theme

The **CrestApps Theme** (`CrestApps.OrchardCore.CrestAppsTheme`, base theme TheTheme) shows the logo and site name, the `alias:main-menu` menu and the `Navbar` shape (cart link, market picker, user menu) in its header, and has the `Header`, `Title`, `Messages` and `Footer` zones. Search and filters are on the home page's listing. Change colors, fonts and the logo in the admin, or build a child theme (see `orchardcore-crestapps-theme`).

## Jobs

Each runs once per tenant, whatever the number of servers, while its feature is on; manage them under **Tools > Jobs > Schedules**.

| Task | Feature | Schedule |
| --- | --- | --- |
| Checkout payment reconciliation | Checkout | Every 5 minutes |
| Expired carts cleanup | Carts | Hourly |
| Abandoned orders | Orders | Every 15 minutes |
| Checkout recovery emails | Orders | Every 15 minutes |
| Expired stock holds | Inventory | Every 5 minutes |
| Customer data retention | Customers | Daily at 03:30 |
| Product search indexing | Products | Every 5 minutes |
| Webhook deliveries (`WebhookDeliveriesJob`) | Webhooks (turned on by Commerce Webhooks) | Every minute |
| Pay Later renewals | Pay Later | Every 30 minutes |
| Transaction payment reminders | Transactions | Hourly |
| Agent checkout expiry | Agentic Commerce | Every 5 minutes |
| Signing key rotation (store signing keys) | Agentic Commerce (shared signing keys) | Daily at 03:17 |
| Agent product feeds push | Agent Product Feeds | Daily at 02:30 |
| Send orders to fulfillment partners | Fulfillment Partners | Every minute |

## What to back up

- The tenant database (orders, carts, customers, coupons, stock, shipments, download rights, reviews).
- Digital files at `App_Data/Sites/{tenant}/DigitalFiles/`.
- Data Protection keys: download links, guest order links and webhook secrets depend on them.

## Several nodes

- Enable `OrchardCore.Redis`, `OrchardCore.Redis.Lock`, `OrchardCore.Redis.Cache`, `OrchardCore.Redis.Bus`. Checkout finalization, webhooks, coupon uses, order numbers and download counts are decided under `IDistributedLock`.
- Share the `DigitalFiles` folder and the Data Protection keys (`OrchardCore.Redis.DataProtection` or Azure data protection).

## Throttling

| What | Limit |
| --- | --- |
| `POST cart/add`, `cart/update`, `cart/remove` | The `Cart` rate-limit group of Orchard Core Rate Limits |
| Starting a payment, checking its status | 20 attempts per 5 minutes per client address and checkout (`PaymentRateLimitOptions`) |
| Coupon codes, guest order lookup | Same limit per client address (and per email for lookup) |
| Address suggestions | `address-autocomplete` group, 60 per minute per visitor |

Counts are per tenant. Every commerce record is tenant-isolated.

## Recipe checklist for a store

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.Products",
        "CrestApps.OrchardCore.Products.Listing",
        "CrestApps.OrchardCore.Carts",
        "CrestApps.OrchardCore.Checkout",
        "CrestApps.OrchardCore.Orders",
        "CrestApps.OrchardCore.Customers",
        "CrestApps.OrchardCore.Transactions",
        "CrestApps.OrchardCore.Receipts",
        "CrestApps.OrchardCore.Inventory",
        "CrestApps.OrchardCore.Shipping",
        "CrestApps.OrchardCore.Taxation",
        "CrestApps.OrchardCore.Stripe",
        "CrestApps.OrchardCore.PayLater",
        "CrestApps.OrchardCore.Commerce.Webhooks"
      ],
      "disable": []
    }
  ]
}
```
