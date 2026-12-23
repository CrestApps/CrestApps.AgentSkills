---
name: orchardcore-admin-schemes
description: Skill for the Orchard Core 4.0 TheAdmin redesign and its admin schemes. Covers scheme records with their four colors, typography, density, corners, horizontal form layout and content width, Design > Themes > Schemes, the default scheme, the per-user scheme picker and its cookie, the seven built-in schemes, the AdminSchemes recipe step and Admin Schemes deployment step, the schemes.css stylesheet, the --ta-* design tokens, ta-content-fluid, dark mode utilities and nested color modes, TheOldAdmin and how to switch to it, and the breaking changes for custom admin themes and Layout overrides. Use this skill when requests mention admin schemes, admin colors, rebranding TheAdmin, dark mode of the admin, the admin content width, the horizontal form layout, TheOldAdmin, or upgrading a custom admin theme to the new TheAdmin. Strong matches include AdminScheme, AdminSchemes, DefaultSchemeId, HorizontalFormLayout, ContentWidth, data-ta-scheme, --ta-primary, ta-content-fluid, TheOldAdmin, and OrchardCore.Themes.TheAdmin.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core Admin Schemes and the TheAdmin Redesign

In Orchard Core 4.0 **TheAdmin** was redesigned, and its colors, fonts, text size, density and corners come from a **scheme**. Every admin page keeps its markup (Bootstrap 5.3 and the shapes of the theme), so views built for TheAdmin keep working; only the look and the frame change. The previous look ships as a separate theme, **TheOldAdmin**.

Related skills: `orchardcore-admin` (admin settings, menu, branding), `orchardcore-admin-edit-views` (`ocat-*` forms and cards), `orchardcore-theming` and `orchardcore-theme-creator` (custom admin themes).

## What Changed in TheAdmin

- The menu runs the whole height of the window, with the branding at its top (`div.ta-sidebar-brand`); the top bar starts where the menu ends and repeats the branding (`div.ta-topbar-brand`) only when the menu is a drawer. The current page is a filled pill of the scheme's primary color.
- The top bar and the sticky bottom action bar take the page color with a soft shadow; cards, lists and fields are drawn on the surface color.
- `AdminList` lists render as cards with a toolbar in the scheme's primary color and, in the Grid layout, sentence case column headers.
- Tabs are an underlined strip above a pane drawn as a card. Log in, registration, password and two-factor pages show the branding above a card.
- Every admin form groups its fields in cards (see `orchardcore-admin-edit-views`).
- Lato (SIL Open Font License 1.1) is served by the theme, the default font; the admin never calls a font CDN. The package is licensed `BSD-3-Clause AND OFL-1.1`.
- Page titles are shown in the top bar by default (`AdminSettings.DisplayTitlesInTopbar` defaults to `true`).
- Nested dropdown actions (for example **Localizations** in a row's actions menu) expand inside their containing menu, and dropdowns never open under the fixed top bar.
- In dark mode the Bootstrap color utilities (`.text-primary`, `.text-secondary`, `.text-success`, `.text-danger`, `.text-warning`, `.text-info`) and the `.btn-outline-secondary` and `.btn-outline-danger` buttons are remapped to readable colors. An element with its own `data-bs-theme` takes the scheme tokens of that mode instead of inheriting those of `<html>`.

## Managing Schemes

| Task | Where |
|---|---|
| List, add, edit, delete schemes | **Design → Themes**, **Schemes** button on the cards of TheAdmin and of the themes built on it (route `Admin/TheAdmin/Schemes`), shown while TheAdmin (or a theme built on it) is the current admin theme |
| Permission | `ApplyTheme` (OrchardCore.Themes) for every action of the schemes controller |
| Default scheme | **Set as default** in the actions menu of a row; the list marks it **Default**. The default scheme can't be deleted. |
| User pick | Theme menu of the top bar (**Toggle theme**), under **Mode** (**Auto**, **Light**, **Dark**) and **Scheme**; the default scheme reads "{name} (default)" and picking it follows the site's choice again |

- The user's pick is kept in a `{TenantName}-TheAdmin-scheme` cookie (renamed with `OrchardCore:Cookies:TheAdmin:Scheme`). The theme menu is shown when **Settings → Admin → Enable theme toggler** (`AdminSettings.DisplayThemeToggler`) is on.
- The editor has the **Scheme**, **Typography and shape** and **Advanced** sections and a live light and dark **Preview**. Colors are typed as `#rrggbb` or picked; a color too faint for its text is deepened, and the preview shows the result.
- TheAdmin starts with seven schemes: **Gray** (`gray`, the default, the colors of the previous TheAdmin with a light menu), **Blue**, **Ocean**, **Forest**, **Plum**, **Sunset** and **Graphite**. The `AdminSchemesMigrations` migration imports them once from `Migrations/admin-schemes.recipe.json` (at setup, or on the first start after the upgrade). They are ordinary records afterwards: a deleted one doesn't come back. With no scheme left, the admin falls back to Gray.

### A Scheme's Settings

Four colors drive everything else; every derived color is checked for 4.5:1 text contrast and 3:1 for control boundaries and focus indicators (WCAG 2.2 AA), in the light and the dark mode.

| Color | Used for |
|---|---|
| Primary | Buttons, links, the current page of the menu, checked boxes, the list toolbar |
| Deep | Headings and the top of the menu; the default hue of surfaces |
| Ink | The bottom of the menu, the darkest surface |
| Accent | Links and highlights on dark surfaces |

| Editor label | Recipe property | Values |
|---|---|---|
| **Light menu** | `LightMenu` | Light gray menu with dark text in light mode |
| **Font**, **Heading font** | `FontFamily`, `HeadingFontFamily` | `lato`, `system`, or font families separated by commas (installed on the users' devices) |
| **Font size** | `FontScale` | 0.875 to 1.125 (14 px to 18 px, relative to the browser size) |
| **Corners** | `RadiusScale` | 0 (Square), 0.5 (Subtle), 1 (Default), 1.5 (Round); 0 to 1.5 |
| **Density** | `Density` | 0.75 (Compact), 1 (Default), 1.25 (Comfortable) |
| **Horizontal form layout** | `HorizontalFormLayout` | Labels beside their editors from 768 px up |
| **Content width** | `ContentWidth` | **Full width** (empty), 1140, 1320 or 1600 in the editor; 960 to 2560 in a recipe |
| **Surface hue**, **Surface saturation** | `Hue`, `Saturation` | 0 to 360, 0 to 1 |
| **Text on primary**, **Page**, **List toolbar**, **Page tint**, **Dark page tint** | `OnPrimary`, `Page`, `Toolbar`, `Tint`, `TintDark` | `#rrggbb` |
| **Position** | `Position` | Order in the pickers |

## AdminSchemes Recipe Step

An entry whose `ItemId` matches a stored scheme replaces it; any other is added. `ItemId` is lowercase letters, digits and dashes starting with a letter (generated when empty). `Name`, `Primary`, `Deep`, `Ink` and `Accent` are required. `DefaultSchemeId` is optional.

```json
{
  "steps": [
    {
      "name": "AdminSchemes",
      "Schemes": [
        {
          "ItemId": "harbor",
          "Name": "Harbor",
          "Primary": "#1f6f8b",
          "Deep": "#123c4c",
          "Ink": "#081a21",
          "Accent": "#5bc0de",
          "LightMenu": false,
          "HorizontalFormLayout": true,
          "ContentWidth": 1320,
          "FontFamily": "Georgia, serif",
          "FontScale": 1,
          "Density": 1,
          "RadiusScale": 1
        }
      ],
      "DefaultSchemeId": "harbor"
    }
  ]
}
```

The **Admin schemes** deployment step (category Theming, needs `OrchardCore.Deployment`) exports every scheme and the default one in the same format.

## Stylesheet and Design Tokens

- The schemes are compiled into one stylesheet, `~/TheAdmin/schemes.css`, rebuilt once per change and versioned by a hash of its text. The layout sets `<html data-ta-scheme="{id}">`, and each scheme's rules live under that selector.
- Every component reads the same tokens, so a theme that depends on TheAdmin can restyle the admin by overriding them, without rebuilding its Sass:

| Tokens | Purpose |
|---|---|
| `--ta-font-size-xs`, `-sm`, `-md`, `-lg`, `-xl`, `-page-title` | Type scale (body and fields `md`; hints, column headers, breadcrumbs and menu items `sm`; badges `xs`) |
| `--ta-font-weight-normal`, `--ta-font-weight-strong` | The two weights |
| `--ta-surface-padding-x`, `--ta-surface-padding-y`, `--ta-row-padding-y`, `--ta-stack-gap`, `--ta-content-padding-x` | Spacing of card bodies, rows, toolbars, table cells, tab panes and pages |
| `--ta-radius-sm`, `--ta-radius-md`, `--ta-radius`, `--ta-radius-lg` | Corners |
| `--ta-primary`, `--ta-link`, `--ta-heading`, `--ta-label`, `--ta-muted`, `--ta-border`, `--ta-control-border`, `--ta-page-bg`, `--ta-surface`, `--ta-toolbar-bg`, `--ta-row-hover-bg`, `--ta-menu-*` | Scheme colors; Bootstrap's `--bs-primary`, `--bs-link-color`, `--bs-border-color`, `--bs-secondary-color` read them |
| `--ta-font-family`, `--ta-heading-font-family`, `--ta-font-scale`, `--ta-density`, `--ta-radius-scale` | Typography and shape set by the scheme |
| `--ta-content-max-width` | The scheme's content width |

```css
/* wwwroot/css/my-admin.css in an admin theme with BaseTheme = "TheAdmin", loaded after TheAdmin's style. */
:root {
    --ta-font-size-page-title: 1.5rem;
    --ta-stack-gap: calc(1rem * var(--ta-density));
}
```

Scheme rules are written under `[data-ta-scheme="{id}"]` (light) and `[data-bs-theme="dark"][data-ta-scheme="{id}"]` (dark), so an override of a scheme token (colors, fonts, scales) must match that specificity. Prefer editing the scheme (or the recipe step) for colors: the scheme derives both modes with checked contrast.

## Content Width

When the scheme sets a content width, the layout's `<div class="ta-content-column">` (breadcrumbs, title, messages, content) is centered at `--ta-content-max-width` on wider screens, and the bottom action bar ends with it. A top bar button (**Full width**) lets each user switch to the whole width; the choice is kept in the browser.

A page that needs the whole width (a designer, a board, a calendar) puts the `ta-content-fluid` class on any element of its content:

```cshtml
<div class="ta-content-fluid">
    <div id="my-board"></div>
</div>
```

## Horizontal Form Layout

Off by default. When a scheme enables it, `schemes.css` overrides the `ocat-*` classes from 768 px up so each label sits beside its editor. Test every new admin view in both layouts: a row that stays stacked when the option is on isn't built with the `ocat-*` classes, so fix the view, not the stylesheet.

## TheOldAdmin

**The Old Admin Theme** (`TheOldAdmin`) keeps the views and stylesheets of the previous TheAdmin, with Bootstrap's colors and the **Auto**, **Light** and **Dark** modes. It has no schemes, no **Schemes** button, no scheme picker and no `--ta-*` tokens. It ships with TheAdmin in `OrchardCore.Application.Cms.Core.Targets`.

A site keeps TheAdmin, and gets the new look, until it switches:

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "TheOldAdmin"
      ]
    },
    {
      "name": "Themes",
      "admin": "TheOldAdmin"
    }
  ]
}
```

- Or make **The Old Admin Theme** current on **Design → Themes**.
- An admin theme built on TheAdmin keeps the old look with `BaseTheme = "TheOldAdmin"`. Template overrides apply to both themes (same shape names).
- Resources have their own names: scripts `the-old-admin` (for `the-admin`) and `the-old-admin-main` (for `admin-main`), style `the-old-admin` (for `the-admin`), files under `~/TheOldAdmin/` (for example `~/TheOldAdmin/css/TheOldAdmin.min.css`).
- Module admin pages are shared by both themes; markup styled only by TheAdmin (such as the icon tile of dashboard cards) falls back to Bootstrap styles.

## Breaking Changes for Custom Admin Themes

- `--oc-admin-*` menu properties still exist but read the scheme's `--ta-menu-*` tokens, and the dark mode no longer redefines them. `--oc-selected-indicator-color` is `transparent`.
- `--oc-top-nav-height` is `4rem`, `--oc-start-navigation-width` `17rem`, `--oc-start-navigation-width-when-compact` `4.75rem`, `--oc-admin-menu-item-height` `2.75rem`.
- The sidebar starts at `top: 0`. The `AdminBranding` shape is rendered once and written in both the sidebar and the top bar, so an override must not put `id` attributes on its elements.
- `Layout.cshtml` overrides must be compared with the new one: the body has the `ta-admin` class, a skip link `a.ta-skip-link` targets `main#ta-main`, and the content sits in `div.ta-content-column`.
- `Layout-Login.cshtml` and `Layout-TwoFactor.cshtml` render `main.ta-auth-page` with the branding and a `div.ta-auth-card` (the log in card keeps `auth-wrapper`).
- The `themes/light` and `themes/dark` Sass partials no longer hold card, modal and badge colors; `.text-bg-theme` and `.bg-theme` use the surface color.
- The `vue-multiselect` styles are still in TheAdmin but obsolete; pickers use `bootstrap-select` (see `orchardcore-resources`).
- Views or themes styled against the previous look: switch to `TheOldAdmin`, or restyle with the `--ta-*` tokens.
