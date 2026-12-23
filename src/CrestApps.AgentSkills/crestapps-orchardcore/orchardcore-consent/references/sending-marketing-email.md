# Sending Marketing E-mail

## A Few Sends From Your Module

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

This suits a few sends. Orchard Core's `MailMessage` can't carry `List-Unsubscribe` headers, so bulk mail goes through the Outreach engine with the Email Messaging Channel's `Messaging` sender (see [Bulk Sends Through Outreach](#bulk-sends-through-outreach)), which adds the one-click headers from an address with its own SMTP server.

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

## A Scope of Your Own

A module that e-mails people about its own records (here, webinar series) adds a scope kind, so a link stops only that series, and a preference source, so the series show under **Your subscriptions** on the e-mail preferences page. `IWebinarSeriesStore` stands for your own store.

### Scope Handler and Preference Source

```csharp
using CrestApps.OrchardCore.Consent.Unsubscribe;

namespace MyCompany.OrchardCore.Webinars;

// Your own store of webinar series and who follows them.
public interface IWebinarSeriesStore
{
    Task<string> GetTitleAsync(string seriesId, CancellationToken cancellationToken);

    Task<IReadOnlyList<WebinarSeriesFollow>> ListFollowsAsync(string email, CancellationToken cancellationToken);

    Task SetFollowingAsync(string seriesId, string email, bool following, CancellationToken cancellationToken);
}

public sealed record WebinarSeriesFollow(string SeriesId, string Title, bool IsFollowing);

public sealed class WebinarUnsubscribeScopeHandler : IUnsubscribeScopeHandler
{
    public const string ScopeKind = "WebinarSeries";

    private readonly IWebinarSeriesStore _series;

    public WebinarUnsubscribeScopeHandler(IWebinarSeriesStore series)
    {
        _series = series;
    }

    public string Kind => ScopeKind;

    // The name the page shows; null when the series no longer exists, so the page offers only "stop all marketing".
    public Task<string> GetTitleAsync(UnsubscribeScope scope, CancellationToken cancellationToken = default)
        => string.IsNullOrEmpty(scope?.Id)
            ? Task.FromResult<string>(null)
            : _series.GetTitleAsync(scope.Id, cancellationToken);

    // Called by the page's Unsubscribe button and by a mail app's one-click POST; must be safe to call twice.
    public Task UnsubscribeAsync(UnsubscribeTicket ticket, CancellationToken cancellationToken = default)
        => string.IsNullOrEmpty(ticket?.Scope?.Id)
            ? Task.CompletedTask
            : _series.SetFollowingAsync(ticket.Scope.Id, ticket.Address, following: false, cancellationToken);
}

public sealed class WebinarEmailPreferenceSource : IEmailPreferenceSource
{
    private readonly IWebinarSeriesStore _series;

    public WebinarEmailPreferenceSource(IWebinarSeriesStore series)
    {
        _series = series;
    }

    public async Task<IReadOnlyList<EmailPreferenceChoice>> ListAsync(string address, CancellationToken cancellationToken = default)
    {
        var follows = await _series.ListFollowsAsync(address, cancellationToken);

        return follows
            .Select(follow => new EmailPreferenceChoice
            {
                Scope = new UnsubscribeScope { Kind = WebinarUnsubscribeScopeHandler.ScopeKind, Id = follow.SeriesId },
                Title = follow.Title,
                IsOn = follow.IsFollowing,
            })
            .ToList();
    }

    public async Task<EmailPreferenceChange> SetAsync(string address, UnsubscribeScope scope, bool on, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(scope?.Kind, WebinarUnsubscribeScopeHandler.ScopeKind, StringComparison.Ordinal))
        {
            return EmailPreferenceChange.Unchanged;
        }

        // Turning a choice on is new consent: e-mail a confirmation and return ConfirmationSent when your rules need it.
        await _series.SetFollowingAsync(scope.Id, address, on, cancellationToken);

        return EmailPreferenceChange.Changed;
    }
}
```

The page asks only the source that listed a choice to change it, and only when its switch changed. `EmailPreferenceChoice` also has `Description` and `AwaitsConfirmation` (shown as waiting for the person's confirmation).

### Registration

```csharp
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.Modules;

namespace MyCompany.OrchardCore.Webinars;

public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        // WebinarSeriesStore is your implementation of IWebinarSeriesStore.
        services.AddScoped<IWebinarSeriesStore, WebinarSeriesStore>();
        services.AddScoped<WebinarAnnouncementSender>();
        services.AddUnsubscribeScope<WebinarUnsubscribeScopeHandler>();
        services.AddEmailPreferenceSource<WebinarEmailPreferenceSource>();
    }
}
```

The feature's manifest depends on `ConsentConstants.Features.Consent`. When sending, create the link for the series instead of all marketing:

```csharp
var unsubscribeUrl = await _unsubscribeLinks.CreateUrlAsync(
    email,
    new UnsubscribeScope { Kind = WebinarUnsubscribeScopeHandler.ScopeKind, Id = seriesId },
    cancellationToken);
```

The page then shows **Unsubscribe** (this series) and **Stop all marketing e-mail**.

## Bulk Sends Through Outreach

For more than a handful of recipients, send through the Outreach engine (`orchardcore-outreach`) instead of a loop. Set `OutreachRun.ConsentChannel = ConsentChannels.Email` and `ConsentPurpose = ConsentPurposes.Marketing` so the engine skips opted-out recipients before each send, and put the scope in the run's properties (`OutreachConstants.UnsubscribeScopeKindProperty`, `UnsubscribeScopeIdProperty`) so the Email Messaging Channel's sender adds the link when your renderer gives none. Campaigns and broadcasts from an address with its own SMTP server then carry the one-click `List-Unsubscribe` headers pointing at the same link.

## Override the Page in a Theme

The page is the MVC view `EmailPreferences/Index` of the module. Override it in a theme at `Views/CrestApps.OrchardCore.Consent/EmailPreferences/Index.cshtml` with `@model CrestApps.OrchardCore.Consent.ViewModels.EmailPreferencesViewModel` (`Token`, `IsValid`, `Email`, `ScopeTitle`, `IsAllMarketing`, `CanUnsubscribeScope`, `ScopeStopsAllMarketing`, `Unsubscribed`, `StoppedAllMarketing`, `Choices`, `Saved`, `ConfirmationsSent`, `Refused`). Post the buttons to the route names `ConsentEmailPreferencesUpdate` and `ConsentEmailPreferencesSave` with `asp-route-token`, keep the form tag helpers (they add the antiforgery token), and keep the page changing nothing on `GET`. The controller's route-name constants are internal, so a theme writes the names as strings. The theme's `_ViewImports.cshtml` needs the MVC tag helpers.

```cshtml
@model CrestApps.OrchardCore.Consent.ViewModels.EmailPreferencesViewModel

<section class="container my-5" style="max-width: 36rem;">
    @if (!Model.IsValid)
    {
        <h1 class="h4">@T["This link doesn't work any more"]</h1>
    }
    else if (Model.Unsubscribed || Model.StoppedAllMarketing)
    {
        <h1 class="h4">@T["You're unsubscribed"]</h1>
    }
    else if (Model.IsAllMarketing)
    {
        <h1 class="h4">@T["Unsubscribe from all marketing e-mail?"]</h1>
        <form asp-route="ConsentEmailPreferencesUpdate" asp-route-token="@Model.Token" method="post">
            <input type="hidden" name="stopAll" value="true" />
            <button type="submit" class="btn btn-primary">@T["Unsubscribe"]</button>
        </form>
    }
    else
    {
        <h1 class="h4">@T["Unsubscribe from {0}?", Model.ScopeTitle ?? T["our marketing e-mail"].Value]</h1>
        <form asp-route="ConsentEmailPreferencesUpdate" asp-route-token="@Model.Token" method="post">
            @if (Model.CanUnsubscribeScope)
            {
                <button type="submit" name="stopAll" value="false" class="btn btn-primary">@T["Unsubscribe"]</button>
            }
            @if (!Model.CanUnsubscribeScope || !Model.ScopeStopsAllMarketing)
            {
                <button type="submit" name="stopAll" value="true" class="btn btn-outline-secondary">@T["Stop all marketing e-mail"]</button>
            }
        </form>
    }

    @if (Model.IsValid && Model.Choices.Count > 0)
    {
        <form asp-route="ConsentEmailPreferencesSave" asp-route-token="@Model.Token" method="post" class="mt-5">
            <h2 class="h5">@T["Your subscriptions"]</h2>
            @foreach (var choice in Model.Choices)
            {
                <div class="form-check form-switch">
                    <input class="form-check-input" type="checkbox" role="switch" id="pref-@choice.Key" name="on" value="@choice.Key" checked="@choice.IsOn" />
                    <label class="form-check-label" for="pref-@choice.Key">@choice.Title</label>
                </div>
            }
            <button type="submit" class="btn btn-primary mt-3">@T["Save preferences"]</button>
        </form>
    }
</section>
```

The form tag helper adds the antiforgery token the update and save actions validate. Show `Saved`, `ConfirmationsSent` and `Refused` after a save, as the module's own view does.
