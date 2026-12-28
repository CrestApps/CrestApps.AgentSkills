# CrestApps Theming Examples

## CSS variables

The main variables each scheme sets, for both color modes, next to Bootstrap's own variables. Prefer Bootstrap's; use these in a theme built on Theming.

| Group | Variables |
|---|---|
| Primary | `--cs-primary`, `--cs-primary-hover`, `--cs-primary-active`, `--cs-on-primary` |
| Links | `--cs-link`, `--cs-link-hover` |
| Surfaces | `--cs-page`, `--cs-surface`, `--cs-card`, `--cs-surface-muted` |
| Text | `--cs-text`, `--cs-heading`, `--cs-muted` |
| Borders | `--cs-border`, `--cs-control-border` |
| Navigation bar | `--cs-navbar-bg`, `--cs-navbar-text`, `--cs-navbar-strong`, `--cs-navbar-border` |
| Type and shape | `--cs-font-family`, `--cs-heading-font-family`, `--cs-font-scale`, `--cs-radius-scale`, `--cs-density`, `--cs-content-width` |

Style one scheme with `[data-cs-scheme="{ItemId}"]`.

## A theme that isn't built on the CrestApps Theme

Reference `CrestApps.OrchardCore.Theming.Abstractions` and depend on the feature, so the theme's card gets the **Schemes** and **Settings** buttons:

```csharp
using CrestApps.OrchardCore.Theming;
using OrchardCore.DisplayManagement.Manifest;

[assembly: Theme(
    Name = "Fabrikam",
    Dependencies = [ThemingConstants.Features.Area])]
```

| Service | Members |
|---|---|
| `IThemeSchemeService` | `ListAsync()`, `GetDefaultAsync()`, `GetCurrentAsync()` (the visitor's choice, else the default), `GetStylesheetUrlAsync()` (an app-relative `~/` path), `CookieName` |
| `IThemeBrandingService` | `GetAsync()` returns `ThemeBranding` with `SiteName`, `LogoUrl`, `DarkLogoUrl` and `ShowSiteName` |

In the layout:

- Set `ThemingConstants.SchemeAttribute` (`data-cs-scheme`) on `<html>` to the current scheme's `ItemId`.
- Add the stylesheet with `asp-src="@Url.Content(await Schemes.GetStylesheetUrlAsync())"`.
- Put `<shape type="ThemeSchemePicker" />` inside a dropdown menu. It renders the menu items, and nothing with a single scheme.

## Add a card to the theme's Settings page

Keep the settings, driver and view in a module, not in the theme. The **Logo** card is at position 10 and **Site name** at 20.

```csharp
using CrestApps.OrchardCore.Theming;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using OrchardCore.DisplayManagement.Entities;
using OrchardCore.DisplayManagement.Handlers;
using OrchardCore.DisplayManagement.Views;
using OrchardCore.Localization;
using OrchardCore.Settings;

namespace Contoso.Site.Drivers;

public sealed class ContosoFooterSettings
{
    public string Text { get; set; }
}

public class ContosoFooterSettingsViewModel
{
    public string Text { get; set; }
}

public sealed class ContosoFooterSettingsDisplayDriver : SiteDisplayDriver<ContosoFooterSettings>
{
    private static readonly LocalizationSource _footerSource = LocalizationSource.Create<ContosoFooterSettingsDisplayDriver>("Footer");

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IAuthorizationService _authorizationService;

    public ContosoFooterSettingsDisplayDriver(IHttpContextAccessor httpContextAccessor, IAuthorizationService authorizationService)
    {
        _httpContextAccessor = httpContextAccessor;
        _authorizationService = authorizationService;
    }

    protected override string SettingsGroupId
        => ThemingConstants.SettingsGroupId;

    public override IDisplayResult Edit(ISite site, ContosoFooterSettings settings, BuildEditorContext context)
        => Initialize<ContosoFooterSettingsViewModel>("ContosoFooterSettings_Edit", model => model.Text = settings.Text)
            .Location(l => l.Zone("Content", "3").Card(_footerSource, "30"))
            .RenderWhen(AuthorizeAsync)
            .OnGroup(SettingsGroupId);

    public override async Task<IDisplayResult> UpdateAsync(ISite site, ContosoFooterSettings settings, UpdateEditorContext context)
    {
        if (!await AuthorizeAsync())
        {
            return null;
        }

        var model = new ContosoFooterSettingsViewModel();

        await context.Updater.TryUpdateModelAsync(model, Prefix);

        settings.Text = model.Text;

        return Edit(site, settings, context);
    }

    private Task<bool> AuthorizeAsync()
        => _authorizationService.AuthorizeAsync(_httpContextAccessor.HttpContext?.User, ThemingPermissions.ManageSiteTheme);
}

// In Startup.ConfigureServices:
// services.AddSiteDisplayDriver<ContosoFooterSettingsDisplayDriver>();
```

Keep the permission check in the driver: the page also opens for people with only **Manage settings**.
