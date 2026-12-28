---
name: orchardcore-module-creator
description: Creates new Orchard Core modules in a solution that consumes Orchard Core packages, with the ocmodulecms project template, proper structure, manifest, startup, and Orchard Core 4.0 patterns. Use when the user needs to create a module, add content parts, fields, drivers, handlers, settings, admin pages with breadcrumbs, admin lists and editor cards, UI text that follows the casing standard, minimal API endpoints with Problem Details errors, permissions with LocalizationSource descriptions, RequiredStartup components, temporary files with ITempDirectoryProvider, secure uploads with FileCreationService, or ES module editor scripts without jQuery. Use this skill when requests mention dotnet new ocmodulecms or creating a module. Strong matches include OrchardCore.Modules, OrchardCore.Module.Targets, OrchardCore.ProjectTemplates, StartupBase, RequireFeatures, RequiredStartup, FeatureAttribute, OCSG002, DisplayDriver, AdminNavigationProvider, IPermissionProvider.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core Module Creator

Step-by-step creation of a module for an Orchard Core site built on NuGet packages, with code templates for each kind of component. `orchardcore-modules` covers module structure, feature design, and installing third-party modules in more depth; a short section at the end lists what differs when contributing to the Orchard Core repository itself.

## Prerequisites

- .NET 11 SDK. Orchard Core 4.0 targets `net11.0` only.
- An Orchard Core web project (startup project) referencing `OrchardCore.Application.Cms.Targets`

## Module Creation Workflow

### Step 1: Determine Module Type

| Type | Description | Key Components |
|------|-------------|----------------|
| **Content Part** | Adds data/behavior to content items | Part, Driver, Views |
| **Content Field** | Custom field type | Field, Driver, Views |
| **Settings** | Site-wide configuration | Settings class, `SiteDisplayDriver`, options |
| **Admin Feature** | Admin pages/tools | Controller, Views with `<breadcrumb>` and `<admin-list>`, Menu |
| **API** | JSON endpoints | Minimal API endpoint class + Startup route registration |
| **Job** | Background or scheduled work that has to happen once, whatever the number of servers | `IJob`, `services.AddJob<T>`, `OrchardCore.Jobs` dependency (see `orchardcore-jobs`) |
| **Background Task** | Work every server has to do, such as cleaning its own files or memory | `IBackgroundTask` (see `orchardcore-background-tasks`) |

### Step 2: Scaffold the Project

```bash
dotnet new install OrchardCore.ProjectTemplates
dotnet new ocmodulecms -n Contoso.YourModule -o src/Modules/Contoso.YourModule
dotnet sln add src/Modules/Contoso.YourModule/Contoso.YourModule.csproj
dotnet add src/Contoso.Web/Contoso.Web.csproj reference src/Modules/Contoso.YourModule/Contoso.YourModule.csproj
```

- `--AddPart true --PartName Rating` also generates a `RatingPart` with its driver, handler, settings, migration, and views (`Part` is appended to the name); `-ov` picks the Orchard Core package version.
- Use `dotnet new ocmodulemvc` for a plain MVC module without content management. The matching `dotnet new ocmvc` web template's `_Layout.cshtml` loads Bootstrap 5.3.8 from a CDN pinned with Subresource Integrity (instead of jQuery 2.1.4 and Bootstrap 3.3.5 in 3.x); update the layout of sites created from the older template the same way.
- The module must be referenced **by the web project**; unreferenced modules are not discovered.

### Step 3: Create Required Files

Every module needs:

1. **Manifest.cs** - Module metadata and features
2. **Startup.cs** - Service registration
3. **Contoso.YourModule.csproj** - Project file referencing `OrchardCore.Module.Targets`

Add a `ConfigurationSchema.json` (and the `JsonSchemaSegment` build item) when the module reads a configuration section; see `orchardcore-configuration`. See `references/module-structure.md` for templates.

### Step 4: Add Components Based on Type

**Content Part modules:**
```text
Models/YourPart.cs
ViewModels/YourPartViewModel.cs
Drivers/YourPartDisplayDriver.cs
Views/YourPart.cshtml
Views/YourPart_Edit.cshtml
```

**Admin modules:**
```text
Controllers/AdminController.cs
Views/Admin/Index.cshtml
AdminMenu.cs
Permissions.cs            (IPermissionProvider)
YourModulePermissions.cs  (static permission definitions, usually in a Core/Abstractions project)
```

**Data-storing modules:**
```text
Migrations.cs
Indexes/YourIndex.cs
```

See `references/patterns.md` for code templates and `references/examples.md` for complete examples.

### Step 5: Register in Startup.cs

```csharp
public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddContentPart<YourPart>()
            .UseDisplayDriver<YourPartDisplayDriver>();

        services.AddScoped<IYourService, YourService>();
        services.AddDataMigration<Migrations>();
        services.AddPermissionProvider<Permissions>();
        services.AddNavigationProvider<AdminMenu>();
    }
}

// Recipe steps and deployment services are only used by optional features,
// so register them only when those features are enabled.
[RequireFeatures("OrchardCore.Recipes.Core")]
public sealed class RecipesStartup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddRecipeExecutionStep<YourStep>();
    }
}

[RequireFeatures("OrchardCore.Deployment")]
public sealed class DeploymentStartup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddDeployment<YourDeploymentSource, YourDeploymentStep, YourDeploymentStepDriver>();
    }
}
```

Never register a service that nothing can use. If the manifest of the feature already depends on `OrchardCore.Recipes.Core` or `OrchardCore.Deployment`, directly or through another dependency, register in the feature's own startup instead. A startup for a feature other than the main feature of the module also needs its `[Feature("...")]` attribute. Do the same for workflow activities (`OrchardCore.Workflows`), GraphQL types (`OrchardCore.Apis.GraphQL`) and any other service that only an optional feature uses. See `orchardcore-features` for the full rule.

### Startup Attributes

| Attribute | Effect |
|-----------|--------|
| `[Feature("Id")]` | Binds the startup or component to one of the features **declared by this module's manifest**. |
| `[RequireFeatures("A", "B")]` | Composes the type only when all listed features are enabled. |
| `[RequiredStartup]` (4.0) | Composes the public type for **every tenant**, even when the feature that defines it is disabled. Its services are attributed to `Application.DefaultFeatureId`. Combine with `[RequireFeatures]` to still require other features. |

```csharp
// Always registered, even when 'Contoso.YourModule' is disabled,
// as long as OrchardCore.Contents is enabled.
[RequiredStartup]
[RequireFeatures("OrchardCore.Contents")]
public sealed class AlwaysOnStartup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddScoped<IContentHandler, YourCleanupHandler>();
    }
}
```

- The `OCSG002` analyzer warns when `[Feature("...")]` names a feature that is not declared by the current module; such a target is silently ignored at runtime. To depend on another module's feature, use `[RequireFeatures("...")]` instead of `[Feature("...")]`.
- Shape table providers gated with `[RequireFeatures]` are now honored per shell, so their alternates and wrappers no longer leak into tenants that lack the required feature.

### JSON API Endpoints

When a module exposes an endpoint that primarily returns JSON, prefer Minimal APIs over MVC `ApiController` classes.

```csharp
public override void Configure(IApplicationBuilder app, IEndpointRouteBuilder routes, IServiceProvider serviceProvider)
{
    routes.AddGetWeatherEndpoint();
}
```

```csharp
internal static class GetWeatherEndpoint
{
    public static IEndpointRouteBuilder AddGetWeatherEndpoint(this IEndpointRouteBuilder builder)
    {
        builder.MapGet("api/weather", HandleAsync)
            .WithName("YourModuleGetWeather")
            .AllowAnonymous()
            .DisableAntiforgery();

        return builder;
    }

    [Authorize(AuthenticationSchemes = OrchardCoreConstants.AuthenticationSchemes.Api)]
    private static async Task<IResult> HandleAsync(
        IAuthorizationService authorizationService,
        HttpContext httpContext)
    {
        if (!await authorizationService.AuthorizeAsync(httpContext.User, YourModulePermissions.ViewWeather))
        {
            return httpContext.ChallengeOrForbid(OrchardCoreConstants.AuthenticationSchemes.Api);
        }

        return TypedResults.Ok(new { ok = true });
    }
}
```

- 401/403 responses from the shared `Api` authentication scheme, and responses of endpoints marked `[SkipStatusCodePages]`, now carry an RFC 9457 Problem Details body (`application/problem+json`). Return `TypedResults.Problem(...)` / `ValidationProblem(...)` for your own errors so clients get one format.
- Give each endpoint a unique, stable name with `.WithName(...)` (one per verb, it becomes the OpenAPI `operationId`) so the `OrchardCore.OpenApi` module documents it cleanly; see `orchardcore-openapi`.
- Use MVC controllers for HTML/admin pages; use Minimal APIs for JSON endpoints.

### Orchard Core 4.0 Authoring Rules

- **Display drivers**: build shapes with `Initialize<TModel>()` (prefer the typed-state overloads with `static` lambdas) or `Factory()`; `Shape()` is obsolete. Initializer delegates are `ValueTask`-based. Overrides of the 3-parameter `Factory()` must move to `Factory<TBuilderState, TInitState>()`.
- **Permissions**: declare them in a static `*Permissions` class with `LocalizationSource.Create("Description", typeof(DeclaringType))` descriptions, and expose them through an `IPermissionProvider` registered with `AddPermissionProvider<T>()`. Use the current permission classes (`MediaPermissions`, `SettingsPermissions`, `UsersPermissions`, `DeploymentPermissions`, `GraphQLPermissions`, ...); the old `*.Permissions.*` members and `CommonPermissions` were removed, and `StandardPermissions.SiteOwner` is gone (use the Administrator role).
- **Deployment steps**: derive from `DeploymentStep` and implement `IDeploymentStepDescriptor`: declare the static `Name`, the static `Category` (a `CommonLocalizationSources` member) and, optionally, the static `Title`; see `orchardcore-deployments`. Every *instance* property of type `LocalizationSource` on your own types carries `[JsonIgnore]`. Step titles are sentence case (`All layers`), descriptions sentence case ending with a period.
- **Admin views**: declare the page title with `<breadcrumb name="..." title="@T["..."]">` inside the `Title` zone instead of `<h1>`; render lists with `<admin-list>` so List/Grid layouts work (see `orchardcore-breadcrumbs` and `orchardcore-admin-lists`).
- **Admin forms**: group every form's fields in cards declared by placement, `.Location(l => l.Zone("Content", "1").Card(CommonLocalizationSources.General, "10"))` (a `LocalizationSource`; `S["..."]` doesn't compile), one editor shape per card, with views holding `ocat-*` rows only. A module page editing a view model renders `@await DisplayAsync(Model.Editor)` built with `IDisplayManager<TViewModel>.BuildEditorAsync`/`UpdateEditorAsync` and a `DisplayDriver<TViewModel>` (see `orchardcore-admin-edit-views`). Test views in TheAdmin with the scheme's **Horizontal form layout** on and off.
- **Shared strings**: reuse `CommonLocalizationSources` (`OrchardCore.Localization`) for common words instead of declaring them again: `@Localize(CommonLocalizationSources.Save)` in a Razor view, a menu, tab, card or category name in C#. Pick the member by meaning, for example `Cancel` for a dialog but `RunningOperations.Cancel` to stop a run, `Search` for the category but `Commands.Search` for a search box. Declare module-specific sources in an internal `{Area}LocalizationSources` class.
- **Display types**: use the `OrchardCoreConstants.DisplayType` constants (`Detail`, `Summary`, `DetailAdmin`, `SummaryAdmin`, `SummaryAdminGrid`, `Thumbnail`) in C# instead of strings.
- **UI text**: follow the casing standard below for every `S["..."]`, `T["..."]`, `H["..."]` and `LocalizationSource.Create(...)` string.
- **Admin menu**: derive from `AdminNavigationProvider`; there is no legacy admin menu layout any more.
- **Front-end scripts in admin**: admin pages no longer load jQuery or jQuery UI. Use native DOM APIs and Bootstrap's JS API. Field and part editor scripts that can be injected via Flow, Bag, or Widgets "Add" must use `<script at="Foot" type="module">` and must not wait for `DOMContentLoaded`. Admin Vue apps use Vue 3.
- **Temporary files**: inject `ITempDirectoryProvider` instead of `Path.GetTempPath()`.
- **User uploads**: run every uploaded file through the file event pipeline. Storing it with `IMediaFileStore.CreateFileFromStreamAsync(path, stream)` does **not** do that (it only runs `IMediaCreatingEventHandler`s); use the `MediaFileStoreExtensions.CreateFileFromStreamAsync(fileCreationService, path, stream, ...)` overload, or call `FileCreationService.CreateAsync()` yourself for other stores and abort when `Succeeded` is `false`. See `orchardcore-file-upload-security`.
- **Settings-backed options**: read `IOptionsMonitor<T>.CurrentValue`; see `orchardcore-site-settings`.
- **Configuration sections**: name them `OrchardCore:YourService[:Provider]` without an `OrchardCore_` prefix.
- **Static files**: module `wwwroot` files are served from `/{ModuleId}/...`; the application's own `wwwroot` is resolved through the web root, so do not build paths from `Application.Root`.

### UI Text Casing

Every label, button, title and message follows the Orchard Core UI text standard (`src/docs/contributing/writing-ui-text.md`, OrchardCMS/OrchardCore#20392). Apply it to every `S["..."]`, `T["..."]`, `H["..."]`, `LocalizationSource.Create(...)`, Razor or Liquid string you add, and to the labels you quote in docs.

- **Write everything in sentence case**: only the first word, proper nouns, product names and acronyms start with a capital letter. That covers admin menu items, breadcrumb items, page titles and headings (including modal and dialog titles), deployment steps, buttons and submit actions, links and dropdown actions, field, checkbox and radio labels, select options, tab names and card titles, table column headers, tooltips, placeholders, hints, descriptions, messages, notifications, validation errors and permission descriptions.
- **The only exception is the name of a workflow activity or event**, which stays in Title Case (**Create Content Task**, **Content Created Event**): every word capitalized except *a, an, the, and, but, or, nor, as, at, by, for, from, in, of, on, to, with, vs* unless first or last, and both halves of a hyphenated word. A placeholder keeps its position: `Set {0} Property`.
- **Acronyms and product names keep their casing**: `URL`, `API`, `HTML`, `JSON`, `SQL`, `HTTP`, `ID`, `SMS`, `OpenID Connect`, `JavaScript`, `GitHub`, `Elasticsearch`, `Liquid`, `Orchard Core`. Write **API key**, **Link URL**, **Client ID**, never *Api key*, *Link Url* or *Client Id*.
- **Write "and", never an ampersand** (`&`, `&amp;`): **Save and configure**, not *Save & Configure*. A product or proper name that contains one (`Q&A`) is the only exception.
- **Quote the names of other parts of the screen in single quotes.** When a text names a menu, tab, button, page, card, field, option, outcome or feature, write its exact on-screen text in single quotes, so a word such as *New* isn't read as ordinary text: `Display 'New' menu`, `Enable it on the 'Workflow' tab.` Quote only names; a generic noun stays lowercase and unquoted (`the admin menu`, `The display name can't be empty.`), and capitalizing it mid-sentence is wrong. Don't add quotes around text that is already a link, bold or code.
- Whole sentences (hints, descriptions, messages) end with a period; labels, buttons, menu items and titles don't. Leave placeholders (`{0}`), HTML and format strings in place.
- A menu item, its breadcrumb and the title of the page it opens use the same words.
- After changing a string, regenerate the `.pot` translation templates and update the docs, tests and Playwright selectors that quote it.

| Place | Don't | Do |
|---|---|---|
| Admin menu item | `Remote Clients` | `Remote clients` |
| Breadcrumb | `Create a New Scope` | `Create a new scope` |
| Page title and heading | `Change Password` | `Change password` |
| Button | `Add Widget`, `Save & Configure` | `Add widget`, `Save and configure` |
| Link | `Edit Nodes` | `Edit nodes` |
| Field label | `Display All Content Types` | `Display all content types` |
| Select option | `Checkbox List` | `Checkbox list` |
| Column header | `Content Item Id` | `Content item ID` |
| Permission | `Manage Media Profiles` | `Manage media profiles` |
| Workflow activity | `Create content task` | `Create Content Task` |
| Field label naming a menu | `Display New menu` | `Display 'New' menu` |
| Hint naming a tab | `Enable it on the Workflow tab.` | `Enable it on the 'Workflow' tab.` |
| Validation error | `The Display Name can't be empty.` | `The display name can't be empty.` |
| Acronym in a hint | `The url of the link.` | `The URL of the link.` |

```csharp
builder.Add(S["Tools"], tools => tools
    .Add(S["Remote clients"], S["Remote clients"].PrefixPosition(), clients => clients   // Menu item: sentence case
        .Action("Index", "RemoteClient", "Contoso.Sync")
        .Permission(SyncPermissions.ManageRemoteClients)
        .LocalNav()));

public static readonly Permission ManageRemoteClients = new("ManageRemoteClients",
    LocalizationSource.Create("Manage remote clients", typeof(SyncPermissions)));  // Permission: sentence case

await _notifier.SuccessAsync(H["The remote client has been saved."]);              // Message: sentence ending with a period
```

```cshtml
<breadcrumb name="RemoteClientsEdit" title="@T["Edit remote client"]">          @* Page title: sentence case, same words as the menu *@
    <breadcrumb-item id="RemoteClients" action="Index" controller="RemoteClient" area="Contoso.Sync">@T["Remote clients"]</breadcrumb-item>
</breadcrumb>
<label asp-for="ClientId" class="ocat-label">@T["Client ID"]</label>           @* Label: acronym kept *@
<span class="hint">@T["Shown on the 'Sync' tab of the client."]</span>          @* Hint naming a tab: single quotes *@
<button type="submit" class="btn btn-primary save">@T["Save and sync"]</button> @* Button: "and", never "&" *@
```

### Step 6: Build and Test

```bash
dotnet build
dotnet run --project src/Contoso.Web

# Enable the feature in Admin → Tools → Features, or with a recipe "feature" step
```

Use the `orchardcore-tester` skill to verify the feature in a browser.

## Quick Reference

### Naming Conventions

| Item | Convention | Example |
|------|------------|---------|
| Module project and ID | `Company.ModuleName` | `Contoso.Rating` |
| Namespace | `Company.ModuleName` | `Contoso.Rating` |
| Feature ID | Module ID, or `Company.ModuleName.SubFeature` | `Contoso.Rating`, `Contoso.Rating.Api` |
| Content Part | `NamePart` | `RatingPart` |
| Driver | `NamePartDisplayDriver` | `RatingPartDisplayDriver` |
| Permissions | `NamePermissions` (static) | `RatingPermissions` |
| View | `PartName.cshtml` | `RatingPart.cshtml` |
| Edit View | `PartName_Edit.cshtml` | `RatingPart_Edit.cshtml` |
| Static files | `~/{ModuleId}/...` | `~/Contoso.Rating/js/rating.js` |

### Common Package References

```xml
<!-- Marks the project as a module (required) -->
<PackageReference Include="OrchardCore.Module.Targets" Version="4.0.0-*" />

<!-- Content parts, fields, drivers -->
<PackageReference Include="OrchardCore.ContentManagement" Version="4.0.0-*" />
<PackageReference Include="OrchardCore.ContentTypes.Abstractions" Version="4.0.0-*" />
<PackageReference Include="OrchardCore.DisplayManagement" Version="4.0.0-*" />

<!-- Admin UI -->
<PackageReference Include="OrchardCore.Admin.Abstractions" Version="4.0.0-*" />
```

### Feature Categories

Use in `Manifest.cs`: `Content Management`, `Content`, `Navigation`, `Security`, `Infrastructure`, `Theming`, `Developer`.

### Inside the Orchard Core repository

Only when contributing a module to Orchard Core itself: create it under `src/OrchardCore.Modules/OrchardCore.ModuleName`, use `ProjectReference`s to `src/OrchardCore/*` projects instead of packages, fill the manifest with `ManifestConstants.OrchardCoreTeam`, `OrchardCoreWebsite`, and `OrchardCoreVersion`, run the app from `src/OrchardCore.Cms.Web`, and follow the repository's `AGENTS.md` for build and test commands.

## References

- `references/module-structure.md` - Directory layout and file templates
- `references/patterns.md` - Code patterns (parts, drivers, handlers, permissions, uploads, temp files)
- `references/examples.md` - Complete module examples
