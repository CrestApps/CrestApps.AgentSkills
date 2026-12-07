# Sending Marketing E-mail With Its Own Unsubscribe Scope

A module that e-mails people about its own records (here, webinar series) adds a scope kind, so a link stops only that series, and a preference source, so the series show under **Your Subscriptions** on the e-mail preferences page. `IWebinarSeriesStore` stands for your own store.

## Scope Handler and Preference Source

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

## Registration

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

The page then shows **Unsubscribe** (this series) and **Stop All Marketing E-mail**.

## Bulk Sends Through Outreach

For more than a handful of recipients, send through the Outreach engine (`orchardcore-outreach`) instead of a loop. Set `OutreachRun.ConsentChannel = ConsentChannels.Email` and `ConsentPurpose = ConsentPurposes.Marketing` so the engine skips opted-out recipients before each send, and put the scope in the run's properties (`OutreachConstants.UnsubscribeScopeKindProperty`, `UnsubscribeScopeIdProperty`) so the Email Messaging Channel's sender adds the link when your renderer gives none. Campaigns and broadcasts from an address with its own SMTP server then carry the one-click `List-Unsubscribe` headers pointing at the same link.

## Override the Page in a Theme

Place `Views/CrestApps.OrchardCore.Consent/EmailPreferences/Index.cshtml` in the theme. The theme's `_ViewImports.cshtml` needs the MVC tag helpers. `GET` must stay read-only.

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
                <button type="submit" name="stopAll" value="true" class="btn btn-outline-secondary">@T["Stop All Marketing E-mail"]</button>
            }
        </form>
    }

    @if (Model.IsValid && Model.Choices.Count > 0)
    {
        <form asp-route="ConsentEmailPreferencesSave" asp-route-token="@Model.Token" method="post" class="mt-5">
            <h2 class="h5">@T["Your Subscriptions"]</h2>
            @foreach (var choice in Model.Choices)
            {
                <div class="form-check form-switch">
                    <input class="form-check-input" type="checkbox" role="switch" id="pref-@choice.Key" name="on" value="@choice.Key" checked="@choice.IsOn" />
                    <label class="form-check-label" for="pref-@choice.Key">@choice.Title</label>
                </div>
            }
            <button type="submit" class="btn btn-primary mt-3">@T["Save Preferences"]</button>
        </form>
    }
</section>
```

The form tag helper adds the antiforgery token the update and save actions validate. Show `Saved`, `ConfirmationsSent` and `Refused` after a save, as the module's own view does.
