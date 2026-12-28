---
name: orchardcore-deployments
description: Skill for authoring Orchard Core deployment plans and custom deployment steps. Covers plan creation, plan recipes, package export and import, export targets, remote deployment, built-in step selection, DeploymentPermissions, custom steps declaring the static Name, Category and Title of IDeploymentStepDescriptor, deployment file path validation, and end-to-end extensibility. Use this skill when requests mention Orchard Core Deployments, a deployment plan, deployment step types, exporting or importing a deployment package, remote deployment, creating deployment steps in code, step categories or titles, or upgrading custom deployment steps to Orchard Core 4.0. Strong matches include OrchardCore.Deployment, OrchardCore.Deployment.Remote, IDeploymentSource, IDeploymentTargetProvider, IDeploymentTargetHandler, DeploymentStep, IDeploymentStepDescriptor, DeploymentPermissions, AddDeployment, DeploymentPlansRecipeStep, and DeploymentPlanResult.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core Deployments

Use deployment plans to export configuration or content as a recipe package, then import that package into another tenant. A plan is an ordered collection of deployment steps. Enable the feature that owns each selected step on the source and target tenant before creating, exporting, or importing the plan.

## Create and run a deployment plan

1. Enable `OrchardCore.Deployment` and the features that contribute the required steps.
2. In **Tools → Deployments → Plans**, select **Add deployment plan**, then open the plan and use **Add step**. The step picker groups steps by category and can be filtered by category.
3. Configure each step and arrange the steps in the order they should be written to `Recipe.json`.
4. Select **Execute**, then a deployment target. **File download** generates a `.zip` package; `OrchardCore.Deployment.Remote` adds remote instances as targets.
5. On the target site, go to **Tools → Deployments** and use **Package import** (`.zip` package or `.json` recipe) or **JSON import** (recipe JSON in an editor). With `OrchardCore.Jobs` enabled, the import is queued as a run of the **Deployment package import** job (`DeploymentImport`): the server that received the package executes it as the user who imported it, and the run shows its errors under **Tools → Jobs → Runs** (see `orchardcore-jobs`). Without it, importing executes the recipe in the request.

Order steps deliberately. For example, enable features first, define content types before content, configure indexes before requesting a rebuild, and create workflow definitions only after their activity-providing features are enabled.

The **Custom file** step rejects a file name that is rooted (`/...`), fully qualified (`C:\...`) or that escapes the package folder (`../...`), and `TemporaryFileBuilder.SetFileAsync()` throws `InvalidOperationException` for such paths, so a custom deployment source must pass package-relative paths to `result.FileBuilder`. When a plan fails while exporting to a file, the error is logged and an error notification is shown on the plan page instead of an unhandled exception.

Package export and import extract and build archives in the tenant-scoped temporary directory provided by `ITempDirectoryProvider`, configured with `OrchardCore:TempDirectory:Path` (see `orchardcore-temp-file-storage`). On hosts with a small system temp volume, point it at a larger mounted file share.

## Permissions

Use the static members of `OrchardCore.Deployment.DeploymentPermissions`:

| Member | Name | Purpose |
|---|---|---|
| `ManageDeploymentPlan` | Manage deployment plans | Create, edit, reorder, and delete plans and their steps. |
| `Export` | Export Data | Execute a plan and export its package. |
| `Import` | Import Data | Import packages or recipe JSON. Security-critical; grant only to trusted roles. |
| `ManageRemoteInstances` | Manage remote instances | Manage remote instances (Deployment.Remote). |
| `ManageRemoteClients` | Manage remote clients | Manage remote clients (Deployment.Remote). |
| `ExportRemoteInstances` | Export to remote instances | Execute a plan to a remote instance (Deployment.Remote). |

## Create a plan with a recipe

The deployment recipe step is named lowercase `deployment`. Its `Type` must be the registered deployment-step factory name, normally the class name, and `Step` must serialize the corresponding `DeploymentStep`. The plan creation fails without changes if any type is unavailable because its feature is disabled.

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "OrchardCore.Deployment",
        "OrchardCore.ContentTypes",
        "OrchardCore.Contents"
      ],
      "disable": []
    },
    {
      "name": "deployment",
      "Plans": [
        {
          "Name": "Configuration",
          "Steps": [
            {
              "Type": "ContentDefinitionDeploymentStep",
              "Step": {
                "Id": "[js: uuid()]"
              }
            },
            {
              "Type": "AllContentDeploymentStep",
              "Step": {
                "Id": "[js: uuid()]"
              }
            }
          ]
        }
      ]
    }
  ]
}
```

The `deployment` recipe step creates or updates plans; it does **not** export their package. Export or execute the resulting plan from the Deployment Plans UI. The **Deployment plans** step (`DeploymentPlanDeploymentStep`) exports plan definitions in this format.

## Built-in deployment steps

Only steps whose owning feature is enabled appear in the picker. The set registered by framework modules is below. Steps that rebuild, reset, or export to a target are operational steps rather than configuration export steps.

| Area | Registered step types |
|---|---|
| Deployment | `CustomFileDeploymentStep`, `RecipeFileDeploymentStep`, `DeploymentPlanDeploymentStep`, `JsonRecipeDeploymentStep` |
| Content | `AllContentDeploymentStep`, `ContentDeploymentStep`, `ContentItemDeploymentStep`, `ExportContentToDeploymentTargetDeploymentStep`, `QueryBasedContentDeploymentStep` |
| Content definitions | `ContentDefinitionDeploymentStep`, `ReplaceContentDefinitionDeploymentStep`, `DeleteContentDefinitionDeploymentStep` |
| Core configuration | `AllFeaturesDeploymentStep`, `SiteSettingsDeploymentStep`, `ThemesDeploymentStep`, `PlacementsDeploymentStep`, `AllLayersDeploymentStep`, `AllRolesDeploymentStep`, `AllQueriesDeploymentStep`, `CustomSettingsDeploymentStep`, `AllRateLimitPoliciesDeploymentStep`, `SecretsDeploymentStep`, `AdminSchemesDeploymentStep` (TheAdmin) |
| Media and templates | `MediaDeploymentStep`, `AllMediaProfilesDeploymentStep`, `AllTemplatesDeploymentStep`, `AllAdminTemplatesDeploymentStep`, `AllShortcodeTemplatesDeploymentStep` |
| Localization, users, tenants | `TranslationsDeploymentStep`, `AllDataTranslationsDeploymentStep`, `AllUsersDeploymentStep`, `CustomUserSettingsDeploymentStep`, `AllFeatureProfilesDeploymentStep` |
| Workflow, menus, maps, search settings | `AllWorkflowTypeDeploymentStep`, `AdminMenuDeploymentStep`, `AllSitemapsDeploymentStep`, `SearchSettingsDeploymentStep` |
| Data | `DataPipelinesDeploymentStep` (all or selected pipelines, without their secrets; see `orchardcore-data-pipelines`) |
| Indexing | `IndexProfileDeploymentStep`, `RebuildIndexDeploymentStep`, `ResetIndexDeploymentStep` |
| Lucene | `LuceneIndexDeploymentStep`, `LuceneIndexRebuildDeploymentStep`, `LuceneIndexResetDeploymentStep` |
| Elasticsearch | `ElasticsearchIndexDeploymentStep`, `ElasticsearchIndexRebuildDeploymentStep`, `ElasticsearchIndexResetDeploymentStep` |
| Azure AI Search | `AzureAISearchIndexDeploymentStep`, `AzureAISearchIndexRebuildDeploymentStep`, `AzureAISearchIndexResetDeploymentStep` |
| Authentication | `FacebookLoginDeploymentStep`, `AzureADDeploymentStep`, `MicrosoftAccountDeploymentStep`, `OpenIdServerDeploymentStep`, `OpenIdValidationDeploymentStep` |

Do not guess step JSON. Create the plan in the admin UI and use its export as the authoritative payload, especially for steps with feature-specific options.

## Remote deployment

Enable `OrchardCore.Deployment.Remote` on the source and target along with `OrchardCore.Deployment`. On the source, register the target under **Remote instances**; on the target, create a matching entry under **Remote clients**. Executing a plan to a remote instance pushes the package to the target's import endpoint, which imports it. See `orchardcore-deployment-remote` for the full setup. Treat the API keys as production secrets, use HTTPS, and ensure the target has every feature required by the imported steps.

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "OrchardCore.Deployment",
        "OrchardCore.Deployment.Remote",
        "OrchardCore.Recipes"
      ],
      "disable": []
    }
  ]
}
```

## Write a custom deployment step

Implement all three pieces in the module that owns the data.

1. Derive a serializable model from `DeploymentStep` (which keeps only `Id`) and implement `IDeploymentStepDescriptor`: declare its static `Name` (a stable string), static `Category` and, optionally, static `Title`, the last two returning shared `LocalizationSource` instances. Add only settings that the editor needs as instance properties.
2. Implement `IDeploymentSource`, preferably by deriving from `DeploymentSourceBase<TStep>`, and append valid recipe JSON to `DeploymentPlanResult.Steps` or files through `result.FileBuilder`.
3. Add a `DisplayDriver<DeploymentStep, TStep>` and the corresponding summary, thumbnail, and edit Razor shapes when the step is configurable.
4. Register the source, step factory, JSON derived type, and driver with the exact `AddDeployment<TSource, TStep, TDisplayDriver>()` overload, in a startup that requires `OrchardCore.Deployment` (see the registration sample below).
5. To add an execution destination (an entry of the **Execute** dialog), implement `IDeploymentTargetProvider`. To change how imported packages are processed, implement `IDeploymentTargetHandler` and register it with `AddDeploymentTargetHandler<TImplementation>()`.

`Category` groups the step in the **Add step** picker. Use a member of `CommonLocalizationSources` (namespace `OrchardCore.Localization`, package `OrchardCore.Abstractions`) when steps of several modules share the category: `Configuration`, `Content`, `ContentManagement`, `Development`, `Infrastructure`, `Search`, `Security` or `Settings`. Declare a module-only category and the `Title` in an `internal static class {Module}LocalizationSources` at the module root. `Title` is the step's display name and the heading and breadcrumb of its add and edit screens, so the edit view needs no heading of its own.

The three members are static, so steps are listed and grouped without being created, and nothing of them is persisted with the plan. The labels are translated at display time with `IStringLocalizerFactory.Localize()`. The PO context is the class that declares the source: `msgctxt "OrchardCore.Localization.CommonLocalizationSources"` for shared categories, `msgctxt "MyModule.MyModuleLocalizationSources"` for the module's own sources. Read the name through the type (`MySettingsDeploymentStep.Name`), for example for the name of the exported recipe step; a step whose type is unavailable is an `UnknownDeploymentStep`.

To list the steps in code, inject `IEnumerable<IDeploymentStepFactory>` and read `Name` (the class name used as `Type` in recipes), `StepType`, `Category` and `Title` from the factories. Keep the type arguments of drivers and services as `DeploymentStep`: `IDeploymentStepDescriptor` has static abstract members, so C# rejects it as a type argument.

Static members are never serialized. An instance property of type `LocalizationSource` on your own models still needs `[JsonIgnore]`; persist a plain string key in step settings instead.

Every object added to `DeploymentPlanResult.Steps` is a recipe step consumed on import. Emit an existing recipe step or ship and enable a matching custom `IRecipeStepHandler` on the target tenant. The example emits `MySettings`, so its companion recipe handler must be available there.

```csharp
using OrchardCore.Localization;

namespace MyModule;

internal static class MyModuleLocalizationSources
{
    public static readonly LocalizationSource MySettings = LocalizationSource.Create("My settings", typeof(MyModuleLocalizationSources));

    public static readonly LocalizationSource Options = LocalizationSource.Create("Options", typeof(MyModuleLocalizationSources));
}
```

```csharp
using System.Text.Json.Nodes;
using OrchardCore.Deployment;
using OrchardCore.Localization;

namespace MyModule.Deployment;

public sealed class MySettingsDeploymentStep : DeploymentStep, IDeploymentStepDescriptor
{
    public static string Name => "MySettings";

    public static LocalizationSource Category => CommonLocalizationSources.Settings;

    public static LocalizationSource Title => MyModuleLocalizationSources.MySettings;

    public bool IncludeSecrets { get; set; }
}

public sealed class MySettingsDeploymentSource
    : DeploymentSourceBase<MySettingsDeploymentStep>
{
    protected override Task ProcessAsync(
        MySettingsDeploymentStep step,
        DeploymentPlanResult result)
    {
        result.Steps.Add(new JsonObject
        {
            ["name"] = MySettingsDeploymentStep.Name,
            ["Enabled"] = true,
        });

        return Task.CompletedTask;
    }
}
```

```csharp
using OrchardCore.Deployment;
using OrchardCore.DisplayManagement.Handlers;
using OrchardCore.DisplayManagement.Views;

namespace MyModule.Deployment;

public sealed class MySettingsDeploymentStepDriver
    : DisplayDriver<DeploymentStep, MySettingsDeploymentStep>
{
    public override Task<IDisplayResult> DisplayAsync(
        MySettingsDeploymentStep step,
        BuildDisplayContext context)
        => CombineAsync(
            View("MySettingsDeploymentStep_Fields_Summary", step)
                .Location("Summary", "Content"),
            View("MySettingsDeploymentStep_Fields_Thumbnail", step)
                .Location("Thumbnail", "Content"));

    public override IDisplayResult Edit(MySettingsDeploymentStep step, BuildEditorContext context)
        => Initialize<MySettingsDeploymentStepViewModel>("MySettingsDeploymentStep_Fields_Edit", model =>
        {
            model.IncludeSecrets = step.IncludeSecrets;
        }).Location(l => l.Zone("Content").Card(MyModuleLocalizationSources.Options, "10"));

    public override async Task<IDisplayResult> UpdateAsync(MySettingsDeploymentStep step, UpdateEditorContext context)
    {
        await context.Updater.TryUpdateModelAsync(step, Prefix, x => x.IncludeSecrets);

        return Edit(step, context);
    }
}

public class MySettingsDeploymentStepViewModel
{
    public bool IncludeSecrets { get; set; }
}
```

Add `Views/Items/MySettingsDeploymentStep.Fields.Summary.cshtml`, `Views/Items/MySettingsDeploymentStep.Fields.Thumbnail.cshtml`, and `Views/Items/MySettingsDeploymentStep.Fields.Edit.cshtml`. The edit view renders only its fields: the card (sentence-case title) comes from the `.Card(...)` of the placement location, so the view writes no card markup. `.Card()` and `.Tab()` take a `LocalizationSource` or an untranslated string; a `LocalizedString` such as `S["Options"]` is a compile error.

```csharp
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.Deployment;
using OrchardCore.Modules;

namespace MyModule;

[RequireFeatures("OrchardCore.Deployment")]
public sealed class DeploymentStartup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddDeployment<
            MySettingsDeploymentSource,
            MySettingsDeploymentStep,
            MySettingsDeploymentStepDriver>();
    }
}
```

Only `OrchardCore.Deployment` uses these services, so register all of them (`AddDeployment`, `AddDeploymentWithoutSource`, `AddDeploymentTargetHandler` and `AddSiteSettingsPropertyDeploymentStep`) in a startup like this one:

- When the manifest of the feature already depends on `OrchardCore.Deployment`, directly or through another dependency, register them in the feature's own startup without `[RequireFeatures]`.
- For a feature other than the main feature of the module, add its `[Feature("MyModule.MyFeature")]` attribute. Without it the step belongs to the main feature and shows even when its own feature is disabled.
- Register the matching recipe step separately, in a startup that requires `OrchardCore.Recipes.Core`, so the site can import the step without having Deployment enabled.

`AddDeployment<TSource, TStep, TDisplayDriver>()` registers the source, a deployment-step factory, derived JSON metadata, and the display driver. Use `AddDeployment<TSource, TStep>()` for a step without an editor, and `AddDeploymentWithoutSource<TStep, TDisplayDriver>()` only for a step that has no source, such as `RecipeFileDeploymentStep`.

## Deployment targets and target handlers

- `IDeploymentTargetProvider.GetDeploymentTargetsAsync()` returns the `DeploymentTarget` entries (`Name`, `Description`, `Route`) offered by **Execute**. `FileDownloadDeploymentTargetProvider` and the remote instances provider are examples.
- `IDeploymentTargetHandler.ImportFromFileAsync(IFileProvider)` processes an imported package. Register it with `services.AddDeploymentTargetHandler<MyDeploymentTargetHandler>();`. The Recipes module registers `RecipeDeploymentTargetHandler`, which executes the package's recipe.

## Upgrading from 3.x

- `DeploymentStep.Name`, `Category` and `Title` are replaced by the static members of `IDeploymentStepDescriptor`, which `AddDeployment<TSource, TStep>()` requires:
  - Before: `public MyStep(IStringLocalizer<MyStep> S) { Name = "MyStep"; Category = S["Content"]; Title = S["My step"]; }`
  - After: `public sealed class MyStep : DeploymentStep, IDeploymentStepDescriptor` with `public static string Name => "MyStep";`, `public static LocalizationSource Category => CommonLocalizationSources.Content;` and `public static LocalizationSource Title => MyModuleLocalizationSources.MyStep;`.
  - Assigning them in a constructor, or overriding them as earlier 4.0 previews required, no longer compiles. The name is no longer saved with the plans; stored plans and recipes that still have it keep loading.
- Remove constructors that took an `IStringLocalizer<TStep>` only to set the labels; built-in steps no longer have them.
- PO contexts of the built-in step labels changed: shared categories such as "Content management" use `msgctxt "OrchardCore.Localization.CommonLocalizationSources"`, and titles use the module's `*LocalizationSources` class (for example `OrchardCore.Lucene.LuceneLocalizationSources`) instead of the step type. Update the `msgctxt` of PO entries that translated these labels; entries without `msgctxt` still apply.
- Code that displayed `step.Category` or `step.Title` reads them from the matching `IDeploymentStepFactory` (match on `StepType`) and translates them with `IStringLocalizerFactory.Localize(factory.Title)`.
- `OrchardCore.Deployment.CommonPermissions` and `OrchardCore.Deployment.Remote.Permissions` were removed. Use `DeploymentPermissions.ManageDeploymentPlan`, `Export`, `Import`, `ManageRemoteInstances`, `ManageRemoteClients`, and `ExportRemoteInstances` (replaces `Remote.Permissions.Export`). Stored role permission names are unchanged.
- The import page posts to its `Index` action with the file in `ImportedPackage` (it was the `Import` action and `importedPackage`). Only `.zip` and `.json` files are accepted, and the JSON of a recipe is checked before it's imported.
- Deployment and recipe archives are written under `OrchardCore:TempDirectory:Path` instead of `Path.GetTempPath()`.
- Custom File step file names and paths passed to `TemporaryFileBuilder.SetFileAsync()` (the `result.FileBuilder` of file exports) that are rooted, drive-qualified or contain `..` segments escaping the package folder are now rejected.

## Videos

Official Orchard Core videos shown on the documentation page:

- [Deployment: Move Configuration and Content Between Sites](https://www.youtube.com/watch?v=FdvZOOeoi9A)
- [Deployment Plans: Choose What to Export](https://www.youtube.com/watch?v=IdScRa614tg)
- [Import: Package and JSON Import](https://www.youtube.com/watch?v=8NVMg07NQwU)
- [Write a Deployment Step](https://www.youtube.com/watch?v=gVsqRULJGHc)
