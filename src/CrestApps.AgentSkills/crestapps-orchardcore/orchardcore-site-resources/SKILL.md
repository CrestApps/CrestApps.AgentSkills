---
name: orchardcore-site-resources
description: Skill for the CrestApps Orchard Core Site Resources module (CrestApps.OrchardCore.SiteResources), which keeps a site's own stylesheets and scripts in the site and serves them minified from their own versioned addresses. Covers global and on-demand resources, front end or admin pages, resources for chosen themes, load order and dependencies, asking for a resource by name from Liquid and Razor, the Design > Site resources screen, the ManageSiteResources permission, caching, the SiteResources recipe step, the deployment step, ISiteResourceService and ISiteResourcesHandler. Use this skill when requests mention custom CSS or JavaScript added from the admin, theme-specific styles without a theme project, a site-wide script, or a site resource that does not load. Strong matches include CrestApps.OrchardCore.SiteResources, SiteResource, SiteResourcePlacement, SiteResourceTarget, SiteResourcesDeploymentStep and /site-resources/.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Site Resources

## Add Stylesheets and Scripts to a Site

You are an Orchard Core expert. Add CSS and JavaScript to a site from the admin, a recipe or code with the CrestApps Site Resources module.

### Guidelines

- Install `CrestApps.OrchardCore.SiteResources` in the web/startup project and enable **Site Resources**.
- Use it for a site's own styles and scripts. A module or theme that ships files defines them with `IConfigureOptions<ResourceManagementOptions>` instead (`orchardcore-resources`).
- Prefer an on-demand resource when only some templates need it; a global one is added to every matching page.
- Whoever holds `ManageSiteResources` can run any script on the site, the admin included. Grant it as you would the administrator role.
- Give a resource in a recipe a fixed `ItemId`, or the recipe can't run twice.

### Features

| Feature | ID | Depends on |
|---|---|---|
| **Site Resources** (category Theming) | `CrestApps.OrchardCore.SiteResources` | Nothing. Recipe and deployment steps come with `OrchardCore.Recipes.Core` and `OrchardCore.Deployment`, JSON schemas with `CrestApps.OrchardCore.Recipes` |

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [ "CrestApps.OrchardCore.SiteResources" ],
      "disable": []
    }
  ]
}
```

## Admin Screen

**Design > Site resources** (`Admin/site-resources`, button **Add resource**) needs **Manage site stylesheets and scripts** (`SiteResourcesPermissions.ManageSiteResources`, security critical, granted to Administrator). Saving changes the site right away; there is no draft. The editor shows the served address and size.

| Setting | Property | Values |
|---|---|---|
| **Name** | `Name` | Unique; 1 to 100 letters, digits, `.`, `-` or `_`, starting with a letter or digit. Can't be a name a module or theme defines for the same type |
| **Description** | `Description` | A note for editors |
| **Type** | `Type` | `Stylesheet` or `Script` |
| **Content** | `Content` | Required, up to 1,048,576 characters |
| **Minify** | `Minify` | On by default. Content that can't be minified is served as written, with a warning in the log |
| **Enabled** | `Enabled` | On by default |
| **Pages** | `Target` | `Frontend` (default), `Admin` or `Everywhere` |
| **Themes** | `Themes` | Theme ids such as `TheBlogTheme`; empty means every theme |
| **Added to** | `Placement` | `Global` (default, every page) or `OnDemand` (only pages whose templates ask for it by name) |
| **Location** | `Location` | Scripts only: `Foot` (default) or `Head`. Stylesheets are always in the head |
| **Depends on** | `Dependencies` | Resources of the same type loaded first, optionally with a version, such as `bootstrap:5`. No loops |
| **Order** | `Position` | The order among site resources |

## Ask for an On-Demand Resource

Liquid, in a template or a theme:

```liquid
{% style name: "pricing-table" %}
{% script name: "image-slider", at: "Foot" %}
```

Razor:

```cshtml
<style asp-name="pricing-table"></style>
<script asp-name="image-slider" at="Foot"></script>
```

A template may keep asking for a resource that is disabled, or that belongs to other pages or another theme: nothing is added. Asking for a **deleted** resource fails the page, as with any unknown resource name, so remove it from the templates first.

## Serving and Caching

- Address: `/site-resources/{name}.css` or `.js`, with `?v=` and a hash of the content, under the tenant's URL prefix.
- The current version is cached for a year (`immutable`). An address without the version, or with an old one, is revalidated with an ETag.
- Front-end resources are public, so never put secrets in them. A resource for the admin only returns 404 to people without **Access admin panel**. A disabled one returns 404.
- Resources are kept in one cached document, so pages make no database query for them.
- They are added to MVC views and Razor Pages results only.

## Recipe and Deployment

The `SiteResources` step takes `Resources`; `Name`, `Type` and `Content` are required.

```json
{
  "steps": [
    {
      "name": "SiteResources",
      "Resources": [
        {
          "ItemId": "4srcs000000000000000000001",
          "Name": "site-theme",
          "Type": "Stylesheet",
          "Content": ":root { --brand: #0f766e; } a { color: var(--brand); }",
          "Target": "Frontend",
          "Themes": [ "TheBlogTheme" ],
          "Placement": "Global"
        },
        {
          "ItemId": "4srcs000000000000000000002",
          "Name": "image-slider",
          "Type": "Script",
          "Content": "document.querySelectorAll('.slider').forEach(s => s.classList.add('ready'));",
          "Placement": "OnDemand",
          "Location": "Foot"
        }
      ]
    }
  ]
}
```

- An entry updates the resource with the same `ItemId`. Without one it is always added as new, and a name already in use is refused.
- An `ItemId` is 26 lowercase letters and digits, without `i`, `l`, `o` and `u`. An invalid one is replaced by a new id.
- The **Site resources** deployment step (`SiteResourcesDeploymentStep`, category **Design**) exports every resource. The minified content and version are worked out again on import.

## Extend It

Reference `CrestApps.OrchardCore.SiteResources.Abstractions`. `ISiteResourceService` has `GetPageResourcesAsync(isAdmin, themeId)`, `GetUrl(resource)` and `Prepare(resource)`. Create or change resources in code with `INamedCatalogManager<SiteResource>`.

`ISiteResourcesHandler` changes what one page is offered. Add, replace or remove entries:

```csharp
using CrestApps.OrchardCore.SiteResources.Services;
using Microsoft.AspNetCore.Http;

namespace MyModule.Services;

public sealed class HideChatWidgetHandler : ISiteResourcesHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HideChatWidgetHandler(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Task ResolvingAsync(SiteResourcesResolvingContext context)
    {
        if (_httpContextAccessor.HttpContext?.Request.Path.StartsWithSegments("/checkout") == true)
        {
            context.Entries.RemoveAll(entry => entry.Resource.Name == "chat-widget");
        }

        return Task.CompletedTask;
    }
}

// In Startup.ConfigureServices:
// services.AddScoped<ISiteResourcesHandler, HideChatWidgetHandler>();
```

`context` also has `IsAdmin` and `ThemeId`. An entry a handler adds is still left out when it isn't meant for the page's side or theme. A handler that throws is logged and the page goes on.

## Troubleshooting

- **The resource is not on the page**: check **Enabled**, **Pages**, **Themes** and **Added to**. An on-demand resource needs a template that asks for it.
- **"Another site resource is already named" when a recipe runs again**: the entry has no `ItemId`, or another one. Set the id of the existing resource.
- **The name is refused**: a module or theme already defines a resource of that type with it. Choose a prefix of your own.
- **A page fails after a resource was deleted**: a template still asks for it by name.
- **Styles lose to the theme's**: add the theme's stylesheet name to **Depends on**, or use a more specific selector.
- **The script runs before a library is there**: add the library's resource name to **Depends on**.

See `orchardcore-resources` for resources defined by modules, `orchardcore-crestapps-resources` for the libraries CrestApps registers, and `orchardcore-crestapps-theme` for colors, fonts and the logo without CSS.
