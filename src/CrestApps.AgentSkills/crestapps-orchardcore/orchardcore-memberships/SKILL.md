---
name: orchardcore-memberships
description: Skill for the CrestApps Orchard Core Memberships module (CrestApps.OrchardCore.Memberships), which sells access as a product. Covers the MembershipPart (roles, length, people covered, visits, reminder days), the Membership record and its status, households, visit packs and drop-in passes, member cards and front-desk check-in, renewal reminders, IMembershipObserver, MembershipService, orders that grant and revoke, role grants through IRoleGrantService, the Memberships recipe and deployment step, the hourly background task, gating content with Content Access Control, the Memberships sample recipe, Commerce > Memberships and Member check-in with their permissions, AI tools and the storefront account/memberships page. Use it when requests mention selling memberships, family memberships, punch cards or visit packs, checking members in, paid roles, members-only content bought as a product, or granting something when an order is paid.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Memberships

Memberships sells access. Attach the **Membership** part to a product type; buying the product puts the buyer in the part's roles for its length, buying again adds time, and a cancellation, a full refund, the end date or the store takes the roles away. A membership can also cover a household, count visits (visit packs and drop-in passes), and give each person a member card for check-in. Whatever those roles gate (content restricted with Content Access Control, permissions, features) opens and closes with the membership.

Memberships is a one-off purchase through an order. For a renewing, billed-every-cycle plan with roles, use Subscriptions and its entitlements (`orchardcore-subscriptions`). Related skills: `orchardcore-carts` and `orchardcore-orders` (orders and `IOrderEventHandler`), `orchardcore-products`, `orchardcore-checkout`, `orchardcore-content-access-control`, `orchardcore-crestapps-roles`. To sell courses, learning paths or course seats instead of roles, use Learning Commerce (`orchardcore-learning`).

## Feature

| Feature ID | Depends on | Fills |
| --- | --- | --- |
| `CrestApps.OrchardCore.Memberships` (`MembershipsConstants.Feature`) | Commerce, `CrestApps.OrchardCore.Orders`, `OrchardCore.Roles`, `CrestApps.OrchardCore.Resources` | `IOrderEventHandler`, `ICartLineHandler`, `IPersonalDataContributor` |

Install `CrestApps.OrchardCore.Memberships` in the web project. Other modules reference `CrestApps.OrchardCore.Memberships.Abstractions` (contracts and permissions) or `.Core`. The **Memberships sample** recipe (`MembershipsSample`) enables Contents, Roles, Content Access Control, Products, Carts, Orders, Checkout and Memberships, creates a `Member` role, a members-only **Members' Article** type with one article, and a $49 **Annual Membership** product.

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.ContentAccessControl",
        "CrestApps.OrchardCore.Orders",
        "CrestApps.OrchardCore.Checkout",
        "CrestApps.OrchardCore.Memberships"
      ],
      "disable": []
    }
  ]
}
```

## Making a product a membership

`MembershipPart` (it needs roles or visits, or it would sell nothing):

| Property | Meaning |
| --- | --- |
| `RoleNames` | The roles its people are put in. May be empty for a visit pack |
| `DurationDays` | How long it lasts (default 365; `0` never ends) |
| `MaxPeople` | How many people it covers, the buyer included (1 to 20) |
| `Visits` | Visits each unit bought gives, one used per check-in; `0` doesn't count visits, `1` is a drop-in pass |
| `ReminderDays` | Days before the end the buyer is reminded to renew; `0` sends none |

```json
{
  "steps": [
    {
      "name": "ContentDefinition",
      "ContentTypes": [
        {
          "Name": "MembershipPlan",
          "DisplayName": "Membership Plan",
          "Settings": { "ContentTypeSettings": { "Creatable": true, "Listable": true, "Draftable": true, "Versionable": true } },
          "ContentTypePartDefinitionRecords": [
            { "PartName": "TitlePart", "Name": "TitlePart", "Settings": { "ContentTypePartSettings": { "Position": "0" } } },
            { "PartName": "ProductPart", "Name": "ProductPart", "Settings": { "ContentTypePartSettings": { "Position": "1" }, "ProductPartSettings": { "Type": "Service", "DefaultCurrency": "USD", "SalesMode": "Purchasable", "PriceDisplay": "Show" } } },
            { "PartName": "MembershipPart", "Name": "MembershipPart", "Settings": { "ContentTypePartSettings": { "Position": "2" } } }
          ]
        }
      ]
    },
    {
      "name": "Content",
      "data": [
        {
          "ContentItemId": "annualmembership000000000a",
          "ContentType": "MembershipPlan",
          "DisplayText": "Annual Membership",
          "Latest": true,
          "Published": true,
          "TitlePart": { "Title": "Annual Membership" },
          "ProductPart": { "Price": 49, "Currency": "USD", "Sku": "MEMBER-ANNUAL", "IsPurchasable": true },
          "MembershipPart": { "RoleNames": [ "Member" ], "DurationDays": 365 }
        }
      ]
    }
  ]
}
```

## How it works

- **Paid.** `MembershipOrderEventHandler` (an `OrderLineGrantHandlerBase<MembershipPart>`) calls `MembershipService.GrantLineAsync(order, line, part)` for each membership line, once per order and product: it creates a `Membership` or extends the member's active one for that product with `MembershipPeriods.Extend(now, currentEnd, DurationDays, quantity)` (from the current end while it has not passed, else from now; `null` end for an unlimited part). It grants the roles through `IRoleGrantService` (`CrestApps.OrchardCore.Users.Abstractions`, `services.AddRoleGrants()` from Users.Core), which records each grant on the user by source (`Membership`) and source id (the membership); new memberships leave `AddedRoleNames` empty. Line roles and length are read from the product version the order bought. When the buyer is the signed-in user on the request, their sign-in is refreshed so the roles apply at once; paid by webhook, the sign-in catches up later. A guest's order grants nothing.
- **Canceled** order: `RevokeLineAsync(order, line, reason)` ends the active membership each line bought. **Refunded**: only when the order is refunded in full (`OrderRefundStatus.Refunded`).
- **People.** `AddMemberAsync` and `RemoveMemberAsync` add and remove the people it covers (`MembershipMember`: `MemberId`, `Name`, an optional `Party`, their own `CardNumber`). A person who is a user gets the roles, and loses them when removed.
- **Check-in.** `MembershipCheckInService.CheckInAsync(card, checkedInBy)` returns a `MembershipCheckInResult` (`Membership`, `Name`, `Visit`) whose `Status` is `CheckedIn` (one visit used, a `MembershipVisit` saved), `AlreadyCheckedIn` (the same day in the site's time zone, no visit used), `UnknownCard`, `Ended` or `NoVisitsLeft`. Card numbers have 10 characters (`MembershipCards` generates, normalizes and formats them) and show as a QR code.
- **Renewal reminders.** `RemindAsync` records each due reminder once per end date and calls `IMembershipObserver.RenewalDueAsync`. With `OrchardCore.Notifications` on, the buyer gets a **Membership renewals** notification.
- **Ending** (`EndAsync(membership, status, reason)`): revokes the membership's role grants; the member leaves a role only when the membership put them in it and nothing else (another membership, a subscription) still grants it. The security stamp is then updated so an existing sign-in is re-validated. `MembershipRoleGrantSource` reports the roles of memberships made before grants were recorded (from `AddedRoleNames`), so they are kept and removed as before.
- **Expiry**: `MembershipsBackgroundTask` (*Membership end dates*, `15 * * * *`) calls `ExpireAsync` and `RemindAsync`.
- **Cart**: `MembershipCartLineHandler` refuses a membership line to a guest (*Sign in to buy ...*).

`Membership` (collection `Memberships`, `MembershipIndex`): `UserId`, `UserName`, `ContentItemId`, `Title`, `RoleNames`, `AddedRoleNames`, `OrderIds`, `StartsUtc`, `EndsUtc`, `Status`, `EndedReason`, `CardNumber`, `Members`, `VisitsLeft` (`null` when visits aren't counted), `LastVisitUtc`, `ReminderDays` and `ReminderSentUtc`. Visits are in their own `MembershipVisits` collection (`IMembershipVisitStore`). `IMembershipStore`: `ListByUserAsync`, `ListByOrderAsync(userId, orderId)`, `ListEndedAsync`, `PageAsync(search, status, skip, take)`.

## Recipes and deployment

The `Memberships` step creates or updates memberships. The member is named by `UserName` (must exist on the site); a membership is matched by `ItemId`, then by member, product (`ContentItemId`) and `StartsUtc`. An active imported membership grants its `RoleNames` through role grants. The **Memberships** deployment step (*Commerce*) writes every membership, with cards, people, visits left and reminder settings, without the member's user id or `AddedRoleNames`.

```json
{
  "steps": [
    {
      "name": "Memberships",
      "Memberships": [
        { "ItemId": "4ms00000000000000000000001", "UserName": "ana", "ContentItemId": "4gold0000000000000000000001", "Title": "Gold", "RoleNames": [ "Member" ], "StartsUtc": "2026-01-01T00:00:00Z", "EndsUtc": "2027-01-01T00:00:00Z", "Status": "Active" }
      ]
    }
  ]
}
```

## Gating content

Attach `RolePickerPart` with `RolePickerPartContentAccessControlSettings.IsContentRestricted = true` to the content type (Content Access Control). `RoleBasedContentItemAuthorizationHandler` then refuses **View content** to anyone not in one of the item's roles, anonymous visitors included, even when the permission is granted to everyone. Administrators see every item.

## Follow renewals and check-ins

```csharp
using CrestApps.OrchardCore.Memberships.Models;
using CrestApps.OrchardCore.Memberships.Services;
using Microsoft.Extensions.Logging;

public sealed class FrontDeskObserver : IMembershipObserver
{
    private readonly ILogger _logger;

    public FrontDeskObserver(ILogger<FrontDeskObserver> logger)
    {
        _logger = logger;
    }

    public Task CheckedInAsync(Membership membership, MembershipVisit visit, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("A visit was recorded for {Title}. Visits left: {VisitsLeft}.", membership.Title, membership.VisitsLeft);

        return Task.CompletedTask;
    }
}

// Startup: services.AddScoped<IMembershipObserver, FrontDeskObserver>();
```

To stop a check-in until a person signed a waiver, ask `IWaiverComplianceService` first (`orchardcore-waivers`).

## Granting something else when an order is paid

The same pattern serves any "paid order grants X" module. Derive from `OrderGrantHandlerBase` (`CrestApps.OrchardCore.Orders.Core.Services`), which routes paid orders to `GrantAsync` and canceled or fully refunded orders to `RevokeAsync`. When the grant comes from a part on the product, `OrderLineGrantHandlerBase<TPart>` (as Memberships and Downloads use) reads each line's purchased product version and skips lines already granted:

```csharp
using CrestApps.OrchardCore.Orders.Core.Models;
using CrestApps.OrchardCore.Orders.Core.Services;

public sealed class CourseSeatOrderHandler : OrderGrantHandlerBase
{
    protected override Task GrantAsync(Order order, CancellationToken cancellationToken)
    {
        // Enroll order.UserId in the courses on order.Lines. When the order is paid through the checkout this
        // runs inside the completing transaction: throwing rolls the completion back for a retry.
        return Task.CompletedTask;
    }

    protected override Task RevokeAsync(Order order, OrderRevokeReason reason, CancellationToken cancellationToken)
    {
        // reason is OrderRevokeReason.Canceled or Refunded.
        return Task.CompletedTask;
    }
}

// services.AddScoped<IOrderEventHandler, CourseSeatOrderHandler>();
```

## Screens and permissions

- **Commerce > Memberships** (admin route `memberships`, `ManageMemberships`, on Orchard Core's `AdminList`): buyer, people, visits left, roles, end date (shown in the site's time zone), status filter, search by member or card, **End now** (no refund). A membership's page shows its people, cards and latest check-ins.
- **Commerce > Member check-in** (`CheckInMembers`, implied by `ManageMemberships`) takes a scanned or typed card.
- Storefront `account/memberships` (route `AccountMemberships`, shape `AccountMemberships`) lists the memberships a user bought and those that cover them, in the commerce account menu. **Cards and people** (`account/memberships/{itemId}/card`) shows the cards, and lets the buyer add and remove people by name.

## AI tools

With `CrestApps.OrchardCore.AI.Agent` on, these tools can be ticked on an AI profile. The rule in the last column is checked before every call, and ticking a tool gives nobody its permission. Destructive, External and Security tools, and those marked "asks", wait for the person to allow the call. See `orchardcore-ai-tools`.

| Tool | What it does | Kind | Who may call it |
| --- | --- | --- | --- |
| `endMembership` | Ends an active membership now and takes the member out of the roles it added that nothing else still gives them. | Destructive | `ManageMemberships` |
| `listMemberships` | Lists memberships, newest first, with member, product, roles, start and end dates, status and orders; searches by the start of the member's user name and filters by active, expired or ended early. | Read | `ManageMemberships` |

## Troubleshooting

| Symptom | Cause |
| --- | --- |
| Paid but content still hidden | Sign-in not refreshed (paid by webhook); sign out and in, or wait for the security stamp check |
| Role kept after a refund | Only a full refund ends a membership |
| Role kept after ending | Another active membership gives the same role, or the member had the role before |
| A second scan the same day uses no visit | By design; the result is `AlreadyCheckedIn` |
| No renewal reminder | `ReminderDays` is 0, the membership has no end, or Notifications is off |
| Guest cannot add to cart | By design; a membership needs an account |
