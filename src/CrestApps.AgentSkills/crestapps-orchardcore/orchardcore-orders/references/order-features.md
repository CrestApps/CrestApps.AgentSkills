# Order Features

## Invoices and packing slips

`OrderDocumentBuilder` builds an `OrderDocumentViewModel` for the `OrderInvoice` and `OrderPackingSlip` shapes (override in Razor or Liquid). The header comes from `ReceiptSettings` (the Receipts module need not be on); addresses are printed with `IAddressFormatter`.

| Route | Name | Who |
| --- | --- | --- |
| `Admin/orders/{orderId}/invoice` | `OrdersInvoice` | `ManageOrders` |
| `Admin/orders/{orderId}/packing-slip?lines=lineId:qty,...&shipment=N` | `OrdersPackingSlip` | `ManageOrders` |
| `account/orders/{orderId}/invoice` | `AccountOrderInvoice` | The order's user with `ViewOwnOrders` |
| `orders/view/{token}/invoice` | `GuestOrderInvoice` | Anyone with the signed link |

## Orders the store creates

`DraftOrderService` prices chosen products as a cart for the buyer's account (so their own prices apply) and keeps a `Draft` with `Order.Invoice` (`OrderInvoice`: `CreatedBy`, `Note`, `DueUtc`, `SentUtc`, `AddsToOrderId`). Admin routes: `Admin/orders/drafts/create` (`OrdersCreate`), `Admin/orders/{orderId}/edit` (`OrdersEdit`), `Admin/orders/{orderId}/send-invoice` (`OrdersSendInvoice`). `IOrderService.ReplaceLinesAsync(order, pricing)` replaces a draft's lines and raises `LinesChangedAsync`. The buyer pays at `orders/view/{token}/pay` (`GuestOrderPay`) or `account/orders/{orderId}/pay`. **Add items** on a paid order starts a new order.

**Another module's documents.** `DraftOrderService.SendAsync` first asks each `IOrderDocumentSender` (Orders.Core) to send the order; the first that returns an `OrderDocumentSendResult` sends it instead of the order's own email, and the order is marked sent with its `Note`. With Invoicing on, its sender issues an invoice from the draft order (or, for a quote with Invoicing Estimates on, an estimate). The order keeps its pay link and checkout either way. `IOrderDocumentSender.GetInvoiceUrlAsync(order, forStaff)` (default `null`; `OrderDocumentLinks.GetInvoiceUrlAsync` asks every sender) lets the order's **Invoice** links (`OrdersInvoice`, `AccountOrderInvoice`, `GuestOrderInvoice`) open that invoice. The result's `Emailed` and `DocumentNumber` are kept as `OrderInvoice.NotEmailed` and `SentAs`; the order page reads *made but not emailed* when email is not set up.

## Quotes

With `OrderSettings.AllowQuoteRequests`, `QuoteCartActionProvider` adds **Request a quote** (`cart/quote`). `QuoteService.RequestAsync` creates a draft with `Order.Quote` (`OrderQuote`: `RequestedUtc`, `Message`, `Status`, `SentUtc`, `ExpiresUtc`, `RespondedUtc`) and deletes the cart. Staff set `OrderLine.QuotedUnitPrice` (read as invariant text; quoted lines are excluded from discounts) and send it; `QuoteService.CanPay(order, now)` gates payment; `DeclineAsync` cancels as `Declined`. API: `POST me/quotes`, `POST me/orders/{orderId}/decline-quote`.

## Sales channels

`Order.Channel` (`OrderChannels`): `online`, `pos` (with `LocationId`, `RegisterId`, `ShiftId`, staff), `draft`, `agent` (`OrderChannels.Agent`: an AI agent checked out through Agentic Commerce). `OrderIndex` has `Channel`, `LocationId`, `ShiftId`; the orders list (channel filter *Every channel*, *Online*, *Point of sale*, *Drafts sent by staff*, *AI agents*, followed by the CSV export) and API filter by them.

Point of Sale department lines (`ContentType` `PosDepartment`) have the department id as `ContentItemId` and no content item; order code that loads a line's product must tolerate a missing item.

## Order bump and offers

`OrderBumpCheckoutFlowDisplayDriver` renders `CheckoutOrderBump` on the payment step for the `OrderSettings.OrderBumpProductId` product; `OrderCheckoutHandler` adds it as a line on completion. The confirmation renders `OrderConfirmationOffers` with cross-sells.

## Email templates

`CommerceEmail` also carries `Cc` and `Bcc` (blank and repeated addresses dropped), and `CommerceEmailContent.Attachments` (`CommerceEmailAttachment`: `FileName`, a name only, `ContentType`, `OpenAsync` callback opened at send time and disposed afterwards); copies and files are sent whether or not a template of the kind exists. `SendAsync` returns whether it went; `SendWithResultAsync` returns a `CommerceEmailResult` (`Succeeded`, `Error`) saying why not (no email service, no recipient, nothing built, a bad attachment, the provider's error). Neither throws.

`LiquidCommerceEmailTemplates` (Commerce.Core, `ICommerceEmailTemplates`; formerly `LiquidOrderEmailTemplates`) reads `OrderEmailTemplateSettings` (**Settings > Commerce > Emails**, group `order-emails`; the names are kept so existing templates, recipes and plans keep working): a `Layout` with `{{ Content }}` around every email with a kind and an HTML body, and `Templates` by kind (`IsEnabled`, `Subject`, `Body`). The Liquid gets `Content`, `Subject`, `StoreName`, each of the email's `Models` by name (such as `Order`, `Transaction`, `StockItem`), and the email's values (`OrderUrl`, `PayUrl`, `TrackingUrl`, `Carrier`, `ShipmentNumber`, `ReturnNumber`, `ReturnStatus`, `Code`, `Amount`, `RecipientName`, `Message`, `RecoveryUrl`, `ProductUrl`, `Url`). Unparseable Liquid is refused on save; a template that throws falls back to the built email; without the Liquid feature every email goes as built.

| Kind | Feature | Records |
| --- | --- | --- |
| `order-confirmation`, `order-invoice`, `order-quote`, `checkout-recovery` (`OrderEmailKinds`) | Orders | `Order` |
| `order-return` | Returns | `Order` |
| `gift-card` | Gift Cards | `Order` |
| `order-shipped` | Shipping | `Order` |
| `booking` | Bookings | `Order` |
| `b2b-approval-requested`, `b2b-approval-decided` | Accounts B2B | `Order` |
| `stock-alert` | Inventory stock alerts | `StockItem` |
| `review-request` | Reviews | `Order` |
| `payment-reminder` | Transaction Reminders | `Transaction` |
| `payment-receipt`, `payment-refund` (`TransactionEmailKinds`) | Send Payment Receipts | `Transaction` |
| `installment-plan-notice` | Installment plans | `InstallmentPlan` |
| `donation-receipt` | Fundraising | `Donation` |
| `classified-listing` | Classifieds | none |
| `pos-receipt` | Point of Sale | `Order` |

## Recovery emails

`CheckoutRecoveryBackgroundTask` (every 15 minutes) emails a buyer once when an order awaits payment untouched or was canceled because they left, older than `RecoveryDelayHours` and within a week, with a signed `orders/resume/{token}` link (14 days) that resumes the checkout or rebuilds the cart. Requires the site's **Base URL**.

## Gift cards

Feature `CrestApps.OrchardCore.Orders.GiftCards`.

- `GiftCard` (`Orders` collection, `GiftCardIndex`): `Code`, `InitialValue`, `Balance`, `Currency`, `IsEnabled`, `ExpiresUtc`, recipient, `Note`, `OrderId`, `Activity`. `ChangeBalance` is the only way the balance moves.
- Codes: `GiftCardCodes.Generate()` makes 16 characters in groups of four, without 0, O, 1 or I; `Normalize` makes lookups ignore dashes, spaces and case.
- `GiftCardService.IssueAsync` and `AdjustAsync` (under the checkout tender lock).
- Paying: `GiftCardTenderProvider` is the `ICheckoutTenderProvider` with key `gift-card` (`OrderConstants.GiftCardTenderKey`), applied after tax.
- Selling: the migration creates a `GiftCard` content type with `GiftCardPart`; any product type with the part sells cards. `GiftCardOrderEventHandler.PaidAsync` issues one card per unit, disabled while an offline payment is owed. Cancels and full refunds disable unspent cards.
- Admin: **Commerce > Gift cards** (`Admin/gift-cards`, `ManageGiftCards`), on `AdminList`.

## Returns

Feature `CrestApps.OrchardCore.Orders.Returns`.

- `OrderReturn` (`OrderReturnIndex`): `Number` (such as `RMA-261019-K3QZ7`, from the `Orders.Return` series of the shared `INumberSequence`; returns made before 3.0 used `R-261019-K3QZ`), `Lines` (`OrderReturnLine`), `Resolution` (`Refund` or `Exchange`), `Comment`, `StoreMessage`, `RefundedAmount`, `RestockLocationId`, `Status` (`Requested`, `Approved`, `Received`, `Completed`, `Rejected`, `Canceled`).
- `OrderReturnPolicy.GetReturnable` and `IsOpen` (within `ReturnSettings.WindowDays` of payment).
- Buyer: `account/orders/{orderId}/return`, `orders/view/{token}/return`; `OrderReturns_Detail` and `OrderReturns_DetailAdmin` shapes.
- Store: `Admin/returns` (`ManageOrders`) through `OrderReturnService`: approve, reject, receive (restock lines at a location, raising `ReturnedAsync`), refund (through `OrderOperationsService.RefundAsync`), exchanged. A refund that stops part way leaves the return open with `RefundedAmount` recorded, and `OrderReturnPolicy.GetSuggestedRefund` offers only the rest. A return can't be refunded twice, or declined after a part was refunded (`OrderReturnPolicy.CanDecline`).
- `ReturnSettings` (group `returns`): `WindowDays` (30), `Reasons` (up to 20), `AllowExchanges`, `Instructions`.

## Reports

With Reports on (see `orchardcore-reports`), **Reports > Commerce** (`ManageOrders`) gains Sales, Sales by product, Sales by category, Customers, Cohorts and retention, Checkouts, Sales by country, Tax on orders, VAT one-stop shop (OSS), Discounts on orders, Refunds, Disputes and Orders to ship. Amounts stay in their own currency.

With Orchard Core's Admin Dashboard, the **Sales Summary** widget (`SalesSummaryWidget`, `SalesSummaryPart`) shows sales net of refunds today and over two windows of days (7 and 30 by default), the orders counted (all channels, online, point of sale or staff-made) and **Keep for (minutes)** (30 by default, 0 recounts on every visit). With Reports on too, ready-made report widgets (Sales Overview, Sales Trend, Top Selling Products, Sales by Category, Sales by Country, Orders to Ship, Customer Insights, Checkout Conversion, Refunds, Payment Disputes, Discount Codes Used, Tax Collected) put any period on the dashboard; see `orchardcore-reports`.

## Workflow events and automation recipes

With Workflows on: **Order Paid**, **Order Canceled**, **Order Refunded**, **Order Oversold** (`OrderOversoldEvent`, with `Items`) (input `Order`, `OrderId`, `OrderNumber`, `Total`, `Currency`, `CustomerEmail`, plus `Reason`/`Note` or `Amount`/`RefundedAmount`/`FullyRefunded`). Recipes **Automation: thank-you email** and **Automation: canceled order alert** add a `WorkflowType` from `OrderPaidEvent` or `OrderCanceledEvent` to an `EmailTask`.

## Signed links for your own module

```csharp
public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddSignedLinks();
    }
}
```

Use `SignedTokenService` to sign and read a purpose-bound token and `SiteUrlGenerator` for the absolute URL from the site's base URL. Links depend on the tenant's Data Protection keys.
