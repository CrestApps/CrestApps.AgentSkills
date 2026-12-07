# Welcome Offers, Profile Fields and the Welcome Coupon

Mailing Lists gives no offers itself and references no commerce project. Other features thank new subscribers through neutral seams on `IMailingListMemberObserver`; the Checkout bridge's welcome coupon is built only on them.

## The Seams

`MailingListMemberContext` (passed to every observer method):

| Member | Meaning |
|---|---|
| `Member`, `List`, `PreviousStatus`, `Source` | The member as saved, its list, its status before, and why it changed |
| `Silent` | Admin additions, imports, the recipe step and members the provider reported without a site sign-up. Give no offer when it is `true` |
| `ActorUserId` | The admin who added the person, when one did |
| `Additions` | `MailingListMessageAdditions`: `Values` (by name, read in templates as `{{ Values.Name }}`) and `Blocks` (`MailingListContentBlock`: `Title`, `Highlight`, `Text`, `UntilUtc`, `LinkText`, `LinkUrl`, shown as cards) |
| `RequestsVerification` | Set it in `SignedUpAsync` on a list without confirmation to send the claim e-mail (`mailing-list-claim`) instead of the plain welcome; give the offer in `VerifiedAsync` |
| `RequestsProviderPush` | Set it after a change the provider reported, so the member service queues an `Upsert` and the provider writes the member's `Fields` |

- Additions given in `SignedUpAsync` go in the confirmation e-mail; otherwise in the welcome e-mail, which is sent for an offer even when the list's `SendWelcomeEmail` is off. They come back in `MailingListSubscribeResult.Additions` and `MailingListVerifyResult.Additions`, and pages show blocks only once the address is verified.
- Observers run inside the member service's unit of work, after the member is saved and before the commit. Do not commit, and keep them idempotent.
- **Profile fields.** Write values to `context.Member.Fields` and name them with an `IMailingListProfileFieldProvider` (`GetFields()` returning `MailingListProfileField(Name, DisplayName)`). The member's page shows them, personal data exports carry them as `Profile.{Name}`, and a provider with `MapsProfileFields` sends them (Mailchimp maps each to a merge field on the list's card).

### Add a Card to the Welcome E-mail

```csharp
using CrestApps.OrchardCore.MailingLists.Services;
using Microsoft.Extensions.Localization;
using OrchardCore.Settings;

namespace MyCompany.OrchardCore.Newsletter;

public sealed class StarterGuideObserver : MailingListMemberObserverBase
{
    private readonly ISiteService _siteService;

    internal readonly IStringLocalizer S;

    public StarterGuideObserver(ISiteService siteService, IStringLocalizer<StarterGuideObserver> stringLocalizer)
    {
        _siteService = siteService;
        S = stringLocalizer;
    }

    public override async Task VerifiedAsync(MailingListMemberContext context)
    {
        // No offer for people an admin, an import, a recipe or the provider added.
        if (context.Silent || !string.Equals(context.List.Name, "weekly-news", StringComparison.Ordinal))
        {
            return;
        }

        var baseUrl = (await _siteService.GetSiteSettingsAsync()).BaseUrl?.TrimEnd('/');

        if (string.IsNullOrEmpty(baseUrl))
        {
            return;
        }

        var guideUrl = $"{baseUrl}/guides/getting-started";

        context.Additions.Values["GuideUrl"] = guideUrl;
        context.Additions.Blocks.Add(new MailingListContentBlock
        {
            Title = S["Your starter guide"],
            Text = S["Everything you need for your first week."],
            LinkText = S["Read the Guide"],
            LinkUrl = guideUrl,
        });
    }
}

// Startup of a feature that depends on MailingListsConstants.Features.MailingLists:
// services.AddMailingListMemberObserver<StarterGuideObserver>();
```

A custom template then reads `{{ Values.GuideUrl }}`; the built-in e-mail already shows the block through `{{ Content }}` (or `{{ Blocks }}`).

## The Welcome Coupon

Feature **Mailing List Welcome Coupon** (`CrestApps.OrchardCore.Checkout.MailingLists`, module **Checkout for Mailing Lists**, depends on Checkout and Mailing Lists). It adds the **Welcome Coupon** card to the list editor (`MailingListWelcomeCouponDisplayDriver`), the observer `MailingListWelcomeCouponObserver`, the validator `MailingListWelcomeCouponSettingsValidator` and the profile fields `WelcomeCode` and `WelcomeCodeExpires` (**Welcome code**, **Welcome code end**).

| `MailingListWelcomeCoupon` property | Default | Meaning |
|---|---|---|
| `IsEnabled` | `false` | Whether the list gives a code |
| `CouponId` | | The template coupon: a code coupon, not automatic. Tick **Only the generated codes work** (`OnlyGeneratedCodes`) on it so its own code can't be shared |
| `CouponCode` | | The coupon's code kept with its id, so a list deployed to another site finds the coupon by code |
| `Prefix` | `WELCOME-` | Up to 12 letters, digits and dashes |
| `ValidForDays` | 30 | 1 to 3,650; empty follows the coupon's end. A code never outlives the coupon |
| `Timing` | `AfterVerification` | `AtSignup` or `AfterVerification` (`MailingListCouponTiming`) |
| `Delivery` | `Email` | `Email` or `Provider` (`MailingListCouponDelivery`). `Provider` is accepted only when the list's provider keeps the `WelcomeCode` field for the list (for Mailchimp, mapped to a merge field); otherwise the site e-mails the code |

| List confirmation | Issue the code | What the person gets |
|---|---|---|
| `None` | At sign-up | The welcome e-mail with the code |
| `None` | After verification | The claim e-mail; after **Confirm**, the code on the page and in the welcome e-mail |
| `Email` | At sign-up | The code already in the confirmation e-mail, then on the page and in the welcome e-mail |
| `Email` | After verification | After **Confirm**, the code on the page and in the welcome e-mail |
| `Provider` | Either | Issued when the provider reports the confirmation of a site sign-up; e-mailed, or pushed to the provider's profile field when it delivers |

- Codes are issued through Checkout's `ICouponIssuer.IssueAsync(CouponIssueRequest)` with `CustomerEmail` set to the address, the end, `Source = RecordRef("MailingListMember", memberId)` and the idempotency key `mailing-list:{listId}:{hash}`. The hash is CrestApps.Core's `IKeyedHasher` (purpose `MailingLists.WelcomeCoupon`) of the list and the address's abuse key (`EmailAddresses.AbuseKey`: plus tags and Gmail dots folded), so unsubscribing and signing up again, or an alias, never gets a second code.
- The member keeps the issued code's id as `MailingListMemberWelcomeCoupon` in its properties; templates read `{{ Values.WelcomeCode }}`, `{{ Values.WelcomeCodeUrl }}` (the `discount/{code}` link) and `{{ Values.WelcomeCodeExpires }}`.
- Members added silently (admin, import, `MailingListMembers` step, provider-only members) never get a code, also when they confirm later. Members the **Subscribe to Mailing List** workflow task signs up do.
- A signed-in user verified by account gets the code by e-mail at once; the widget never shows it. A code shows on a web page only after verification.
- Checkout's generated codes CSV (**Download them (CSV)** on the coupon) lists each code with its e-mail, end and source. See `orchardcore-checkout` for coupons.

```json
{
  "steps": [
    {
      "name": "MailingLists",
      "MailingLists": [
        {
          "ItemId": "4ml00000000000000000000001",
          "Name": "weekly-news",
          "DisplayText": "Weekly news",
          "Confirmation": "Email",
          "Properties": {
            "MailingListWelcomeCoupon": {
              "IsEnabled": true,
              "CouponId": "4cp00000000000000000000001",
              "CouponCode": "WELCOME15",
              "Prefix": "WELCOME-",
              "ValidForDays": 30
            }
          }
        }
      ]
    }
  ]
}
```

Import the coupon first with Checkout's `Coupons` step. `MailingListWelcomeCoupon` is read only while the welcome coupon feature is on.
