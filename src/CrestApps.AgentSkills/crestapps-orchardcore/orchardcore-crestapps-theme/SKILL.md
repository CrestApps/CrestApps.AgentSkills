---
name: orchardcore-crestapps-theme
description: Skill for the CrestApps Theme (CrestApps.OrchardCore.CrestAppsTheme) and the Theming module behind it (CrestApps.OrchardCore.Theming), the default front-end theme of CrestApps Orchard Core modules. Covers color schemes with light and dark modes, the visitor's scheme picker, fonts, corners, density and content width, the logo and site name set from the admin, the ManageSiteTheme permission, the ThemeSchemes recipe step, ThemeBrandingSettings, deployment steps, --cs CSS variables, child themes, IThemeSchemeService, IThemeBrandingService and adding settings to the theme's page. Use this skill when requests mention the CrestApps theme, site colors or a logo without code, a scheme or dark mode picker, or a theme for a CrestApps store. Strong matches include ThemeScheme, ThemeSchemesDeploymentStep, ThemingConstants, ThemeSchemePicker, data-cs-scheme and the former Storefront theme.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Theme and Theming

## Set Up and Extend the Front-End Theme

You are an Orchard Core expert. Set up the CrestApps Theme, its color schemes and logo, and build themes and views on it.

### Guidelines

- Install `CrestApps.OrchardCore.CrestAppsTheme` in the web/startup project; it brings the Theming module.
- Change colors, fonts, corners and the logo in the admin or a recipe before writing CSS or a child theme.
- In front-end views use Bootstrap classes and variables (`btn-primary`, `text-body-secondary`, `var(--bs-border-color)`), never fixed colors, so they follow the scheme and both color modes and still work in other Bootstrap themes.
- A module never depends on the theme.
- Don't add another logo or color setting for the site's header; read `IThemeBrandingService` and `IThemeSchemeService`.

### Features

| Feature | ID | Depends on |
|---|---|---|
| **CrestApps Theme** (theme, base theme TheTheme) | `CrestApps.OrchardCore.CrestAppsTheme` | Theming |
| **Theming** (enabled only by a theme that depends on it) | `CrestApps.OrchardCore.Theming` | `OrchardCore.Media`, `OrchardCore.Recipes.Core`, `OrchardCore.Themes`, `CrestApps.OrchardCore.Resources` |

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [ "TheTheme", "CrestApps.OrchardCore.CrestAppsTheme" ],
      "disable": []
    },
    {
      "name": "Themes",
      "Site": "CrestApps.OrchardCore.CrestAppsTheme"
    }
  ]
}
```

The **Online store** setup recipe uses this theme.

## Admin Screens

On **Design > Themes**, choose **Make current** on the theme's card. The card of every theme that builds on Theming also has:

| Button | Route | What it does |
|---|---|---|
| **Schemes** | `Admin/theming/schemes` | Add, change, order and delete color schemes; **Make default** is in the row menu |
| **Settings** | `Admin/Settings/site-theme` | Logo, dark mode logo, and what the header shows |

Both need **Manage the site's color schemes and logo** (`ThemingPermissions.ManageSiteTheme`, granted to Administrator). Opening **Themes** itself needs **Apply a theme**.

## Color Schemes

Seven schemes come with the feature: Gray (the default), Blue, Ocean, Forest, Plum, Sunset and Graphite. Exactly one is the default; it can't be deleted until another is made the default.

| `ThemeScheme` property | Meaning |
|---|---|
| `Name` | Unique, up to 100 characters; visitors see it in the picker |
| `Primary`, `Deep`, `Ink`, `Accent` | Required `#rrggbb` colors: buttons and links; navigation bar and headings; the darkest color; links in dark mode |
| `Position`, `IsDefault`, `LightNavbar` | Order in the picker, the default, a light navigation bar in light mode |
| `FontFamily`, `HeadingFontFamily` | Font names separated by commas, or `system`; the visitor's device must have the font |
| `FontScale`, `RadiusScale`, `Density` | 0.875 to 1.125, 0 to 1.5, 0.75 to 1.25 |
| `ContentWidth` | 960 to 2560 pixels |
| `OnPrimary`, `Page`, `Tint`, `TintDark` | Optional colors; `Page` must be light |
| `Hue`, `Saturation` | Optional surface hue (0 to 360) and saturation (0 to 1) |

- Each scheme has a light and a dark mode. Colors are made darker or lighter where needed to reach WCAG 2.2 AA contrast, so a button may not be exactly the color typed.
- With two or more schemes, visitors can pick one in the header's light and dark menu. The choice is kept in a cookie. With one scheme they only switch between light and dark.
- `<html>` carries `data-bs-theme` and `data-cs-scheme` (the scheme's `ItemId`).

## Logo and Site Name

`ThemeBrandingSettings` has `ShowLogo` and `ShowSiteName` (both on), `LogoPath` and `DarkLogoPath` (media library paths; one alone is used in both modes).

- An upload must be a JPEG, PNG, GIF or WebP of at most 1 MB. SVG is not accepted.
- The logo is shown 40 pixels high; upload one at least 80 pixels high.
- The site name is always shown when there is no logo.

## Recipe and Deployment

```json
{
  "steps": [
    {
      "name": "ThemeSchemes",
      "Schemes": [
        {
          "Name": "Contoso",
          "IsDefault": true,
          "Primary": "#7b2d8b",
          "Deep": "#3b1444",
          "Ink": "#1d0a22",
          "Accent": "#c77dff",
          "RadiusScale": 0.5
        }
      ]
    },
    {
      "name": "Settings",
      "ThemeBrandingSettings": {
        "ShowSiteName": false,
        "ShowLogo": true,
        "LogoPath": "images/logo.png",
        "DarkLogoPath": "images/logo-dark.png"
      }
    }
  ]
}
```

- Schemes are matched by `ItemId`, then by name. The built-in ones stay unless you delete them.
- Add the pictures with the `media` step.
- Deployment steps: **Color schemes of the site theme** (`ThemeSchemesDeploymentStep`, category **Design**) and **Site theme settings**. The second exports the logo's paths, not the pictures, so add the **Media** step to the plan.

## Build on It

Child theme, in its `Manifest.cs`:

```csharp
using OrchardCore.DisplayManagement.Manifest;

[assembly: Theme(
    Name = "Contoso",
    BaseTheme = "CrestApps.OrchardCore.CrestAppsTheme")]
```

The layout renders the `alias:main-menu` menu, the `Navbar` shape (cart link, market picker, user menu) and the `Header`, `Title`, `Messages`, `Footer` and `HeadMeta` zones. The `Branding` shape shows the logo and name; a theme that replaces it must read `IThemeBrandingService`, or the settings do nothing.

Services for another theme, CSS variables and a sample that adds a card to the **Settings** page are in [references/theming-examples.md](references/theming-examples.md).

## Troubleshooting

- **Theming can't be enabled by itself**: enable a theme that depends on it.
- **No scheme picker**: there is only one scheme, or the layout doesn't render the `Navbar` shape or the picker.
- **The logo is missing after a deployment**: the pictures were not in the plan. Add the **Media** step.
- **A font has no effect**: the visitor's device doesn't have it. Load the web font with a stylesheet (`orchardcore-site-resources`) and name it in the scheme.
- **Some views ignore the scheme**: they use fixed colors. Use Bootstrap variables.
- **A site from an earlier preview has no theme**: the Storefront theme (`CrestApps.OrchardCore.StorefrontTheme`) no longer exists, nor do its `--storefront-*` variables. Make the CrestApps Theme current.

See `orchardcore-theming` for themes in general, `orchardcore-commerce` for the shapes of store pages, and `orchardcore-site-resources` for CSS added from the admin.
