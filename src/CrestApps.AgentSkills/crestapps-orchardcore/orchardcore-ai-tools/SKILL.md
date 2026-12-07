---
name: orchardcore-ai-tools
description: Skill for registering, authorizing and selecting AI tools (functions) in Orchard Core with CrestApps AI Services (CrestApps.OrchardCore.AI). Covers AddCoreAITool and the AIToolBuilder (WithTitle, WithDescription, WithCategory, WithDependency, Selectable, Hidden, AsWrite, AsDestructive, AsExternal, AsSecurity, RequireApproval), gating tools on AIFeatureIds.Agent, AIModuleTools caller checks, system versus hidden versus selectable tools, how the orchestrator assembles tools, where selections are stored (FunctionInvocationMetadata, ChatInteraction.ToolNames, SelectedToolNames pickers), the AccessAnyAITool and AccessAITool_{toolName} permissions, the generic record tools with AddAIRecordKind and SensitiveValueAttribute, money tools with AIActionPreviewTokens and AIMoneyArguments, and MCP exposure. Use this skill when requests mention Orchard Core AI tools, custom AI functions, AddCoreAITool, AddAIRecordKind, record kinds, tool approval, selectable or system tools, tool permissions, or tools missing for a role.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core AI Tools

A tool is a named `AITool` (usually an `AIFunction`) registered in code. Profiles, templates, chat interactions, and workflow tasks select tools by name; the orchestrator resolves them as keyed services for each request, after an authorization check.

## Guidelines

- Enable `CrestApps.OrchardCore.AI` for the tool pickers, permissions, and access evaluator. Install CrestApps packages in the web/startup project.
- Register a module's tools in a startup marked `[RequireFeatures(AIFeatureIds.Agent)]` (plus `[Feature(...)]` for a non-default feature), so they appear only while **Orchard Core AI Agent** and the module's feature are both on. `AIFeatureIds` (namespace `CrestApps.OrchardCore`, in `CrestApps.OrchardCore.Abstractions`) needs no reference to the AI modules.
- Register a tool with `services.AddCoreAITool<TTool>(name)`; it adds the definition to `AIToolDefinitionOptions` and a keyed `AITool` singleton under the same name. Names must be unique, stable and camelCase.
- **A new tool is a system tool by default.** System tools are auto-included by the orchestrator, never appear in pickers, and are never exposed by the MCP server. Call `.Selectable()` to show it in pickers, or `.Hidden()` to keep it out of pickers while letting a profile (for example a system agent) reference it by name.
- Give every tool that changes data a **kind** (`.AsWrite()`, `.AsDestructive()`, `.AsExternal()`, `.AsSecurity()`): the last three make every call wait for the user's approval.
- A tool runs for whoever is chatting, a public visitor included. Check the caller's own permission, the one the matching admin page checks, before reading or changing data, and refuse when nobody is signed in.
- Descriptions are what the model reads to choose a tool. Describe side effects and required arguments precisely. Never return or accept a secret; return the admin link where a person types it.
- The tools CrestApps.OrchardCore ships are listed in the [tool catalog](../orchardcore-ai-agent/references/tool-catalog.md).

## Register a custom tool

```csharp
using System.Text.Json;
using CrestApps.Core.AI;
using CrestApps.OrchardCore;
using CrestApps.OrchardCore.AI.Core;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using OrchardCore.Modules;

namespace MyModule;

[RequireFeatures(AIFeatureIds.Agent)]
public sealed class AIToolsStartup : StartupBase
{
    internal readonly IStringLocalizer S;

    public AIToolsStartup(IStringLocalizer<AIToolsStartup> stringLocalizer)
    {
        S = stringLocalizer;
    }

    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddCoreAITool<LookupOrderTool>(LookupOrderTool.TheName)
            .WithTitle(S["Look Up Order"])
            .WithDescription(S["Looks up a customer's order status by order number."])
            .WithCategory(S["Commerce"])
            .AsRead()
            .Selectable();
    }
}

public sealed class LookupOrderTool : AIFunction
{
    public const string TheName = "lookupOrder";

    private static readonly JsonElement _schema = JsonSerializer.Deserialize<JsonElement>(
        """
        {
          "type": "object",
          "properties": {
            "orderNumber": { "type": "string", "description": "The order number." }
          },
          "required": ["orderNumber"],
          "additionalProperties": false
        }
        """);

    public override string Name => TheName;

    public override string Description => "Looks up a customer's order status by order number.";

    public override JsonElement JsonSchema => _schema;

    protected override async ValueTask<object> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        // The permission the orders admin page checks, from your module's permission provider.
        if (!await AIModuleTools.IsAuthorizedAsync(arguments.Services, OrderPermissions.ViewOrders))
        {
            return AIToolCallerAuthorization.NotAllowedMessage;
        }

        if (!arguments.TryGetValue("orderNumber", out var value) || value is null)
        {
            return "The orderNumber argument is required.";
        }

        // Resolve scoped services from arguments.Services.
        return $"Order {value} is in transit.";
    }
}
```

The tool is a singleton. Resolve tenant services per call from `arguments.Services`, never through constructor-injected scoped services. `AIModuleTools.GetCaller` and `AIModuleTools.IsAuthorizedAsync(services, permission, resource)` (`CrestApps.OrchardCore.AI.Core`) read the caller from `IUserAccessor`, which the chat hubs publish, then from the request, and return `null` or `false` when nobody is signed in: a background task, or a workflow or recipe that runs outside a signed-in person's request. Prefer them to `AIToolCallerAuthorization.IsAuthorizedAsync`, which reads only `HttpContext` and can refuse a signed-in user over SignalR; return `AIToolCallerAuthorization.NotAllowedMessage` when the check fails.

### Builder methods

| Method | Effect |
|---|---|
| `WithTitle`, `WithDescription`, `WithCategory` | Picker text and grouping (title and description default to the name) |
| `WithPurpose` | Purpose tag the orchestrator can use to discover tools (see `AIToolPurposes`) |
| `WithDependency`, `WithDependencies` | Tools automatically included when this tool is selected |
| `WithoutDependency`, `WithoutDependencies` | Remove a dependency |
| `Selectable()` | Not a system tool, shown in pickers |
| `Hidden()` | Not a system tool, not shown in pickers, still selectable by name |
| `AsRead()`, `AsWrite()` | Kind for tools that only read, or change data that can be changed back; no approval |
| `AsDestructive()` | Deletes or cannot be undone; asks for approval, and **Expose all tools** leaves it out unless named |
| `AsExternal()` | Sends something outside the site, calls a paid service or moves money; asks for approval |
| `AsSecurity()` | Changes access, sign-in, secrets or what the site runs; asks for approval, and **Expose all tools** leaves it out unless named |
| `WithKind(AIToolKind)` | Same as the `As...` methods (`CrestApps.Core.AI.Tooling`) |
| `RequireApproval()` | Asks for approval whatever the kind; use it with `.AsWrite()` for a change everyone sees at once (`setHomepage`, `saveCoupon`) |
| `WithAlias(alias, grantsAccess)`, `WithAliases` | Earlier names of the tool; `grantsAccess: true` (a rename) lets grants of the old name apply |

A tool that asks shows **Allow** and **Deny** in the chat UI and admin widget (AG-UI interrupt), also when an agent calls it (see `orchardcore-ai-chat`). Where nobody can approve (a workflow, a voice call, an SMS conversation, an MCP client), CrestApps.Core offers the tool but it does not run, and the model is told why.

`services.MarkAIToolAnonymousSafe(name)` (`CrestApps.OrchardCore.AI.Core.Extensions`) marks a tool anyone may run, so WebMCP can offer it to visitors who are not signed in (see `orchardcore-ai-webmcp`). Mark only tools that read public data or act on the caller's own data.

`AIToolDefinitionOptions.GetSelectableTools()` returns the tools that are neither system nor hidden.

## How the tool set is built

For every completion, the orchestrator asks its registry providers for tools:

1. `ProfileToolRegistryProvider` returns the tool names configured on the completion context, skipping system tools.
2. `SystemToolRegistryProvider` adds the system tools.
3. Tool instances (`orchardcore-ai-tool-instances`), agents (`orchardcore-ai-agent`), MCP connections, and A2A connections contribute their own entries.
4. Each selected tool's dependencies are added.
5. The tools are materialized and added to the request. Access checks use `IAIToolAccessEvaluator`; Orchard Core registers `OrchardCoreAIToolAccessEvaluator`, which authorizes `AccessAITool` with the tool name as the resource.

When the checks run:

| Moment | Check |
|---|---|
| Editing a profile, template, interaction, workflow task, or the MCP Server card | Pickers list only the selectable tools the editing user may access. |
| Sending a **chat interaction** message | Each selectable tool on the interaction is re-checked for the caller. Denied tools are **removed from the request, not failed**, and a `Warning` log entry lists them. |
| Running an **AI profile** session | No per-user tool check: the profile runs its tools as configured. The tools that change data check the caller's own permission inside, and agents are filtered by the agent permissions (`orchardcore-ai-agent`). |
| System and hidden (dependency) tools | Never checked. |

A hidden tool reaches a session only when the session names it: through a profile or agent selection, a
dependency, or the completion context's `AICompletionContext.ToolNames` (plus `OrchestrationContext.MustIncludeTools`
to keep the selection from dropping it). The call and hand-off tools of automated conversations (`endCall`,
`pressKeys`, `collectSecureDigits`, `transferToLiveAgent`) are registered hidden for this reason: as system tools they
reached every chat on the site. Register channel-only tools the same way.

## Where selections are stored

| Surface | Editor | Storage |
|---|---|---|
| AI Profile | **Capabilities** tab, **Tools** | `FunctionInvocationMetadata.Names` (the legacy `AIProfileFunctionInvocationMetadata` is read and removed on save) |
| AI Profile Template (Profile source) | **Capabilities** tab | `ProfileTemplateMetadata.ToolNames` |
| Chat Interaction | **Capabilities** tab | `ChatInteraction.ToolNames` |
| AI Completion using Direct Config task | **Capabilities** tab | `ToolNames` of the task's embedded `ChatInteraction` |
| Post-session processing | **Data processing & metrics** tab, **Post-session processing** card | Stored apart from the live selection |

Pickers list only the selectable tools the editing user may access, grouped by category, and saving keeps only names the user may access. Ticking an agent hides the tools that agent already carries.

Each checkbox posts its tool's name as `SelectedToolNames` (`SelectedPostSessionToolNames` for post-session tools), so only ticked tools are posted; posting two values per tool broke ASP.NET Core's 1,024 form-value limit once every module was on. An override of `EditProfileTools_Edit`, `ChatInteractionTools_Edit` or `AIProfilePostSession_Edit` that still posts every tool with `IsSelected` keeps working, but should post the names:

```html
<input type="checkbox" name="@Html.NameFor(m => m.SelectedToolNames)" value="@tool.ItemId" checked="@tool.IsSelected" />
```

## Permissions

| Permission | Meaning |
|---|---|
| `AccessAnyAITool` | Use every tool. Security critical; granted to Administrator by default. |
| `AccessAITool` | Base permission checked with the tool name as resource; implied by the two others. |
| `AccessAITool_{toolName}` | Use one tool. Generated for every registered tool and every tool instance function. |

Who may *configure* a tool and who may *run* it are different questions. Editors need the tool permission to select it. Chat interaction users need it at send time. AI profile sessions rely on the profile query permissions (`QueryAnyAIProfile` or `QueryAIProfile_{profileName}`) and on each tool's own caller check, so only attach privileged tools to profiles whose query permission is equally restricted.

### How the caller is resolved

The caller comes from the framework's `IUserAccessor`, not `IHttpContextAccessor`. The AI chat hubs publish the connection principal for each invocation, so checks over SignalR match checks over HTTP.

- **No caller** (a background task, or a workflow or recipe that runs outside a signed-in person's request): the tool permission check is skipped and every configured tool stays available, but tools that check the caller's own permission refuse.
- **Anonymous caller** of a checked request: the check runs, so only what the `Anonymous` role is granted applies.

## Generic record tools

`listRecords`, `getRecord`, `saveRecord` and **`deleteRecord`** (asks for approval) work on every **record kind** an enabled feature registers: a setup catalog such as tax types, exposed under a camelCase name the model passes as `kind`. Each call checks the kind's permission for the signed-in caller, returns only the fields the kind allow-lists, and `saveRecord` replays the record's admin editor through its display drivers (with `dryRun` it only validates; empty `values` returns the field schema). A module adds a kind instead of writing four tools of its own. The contract lives in `CrestApps.OrchardCore.Abstractions` (namespace `CrestApps.OrchardCore.AI.Records`). Trimmed from Taxation's `taxType` registration:

```csharp
using CrestApps.Core.Services;
using CrestApps.OrchardCore.AI.Records;
using CrestApps.OrchardCore.Taxation.Core;
using CrestApps.OrchardCore.Taxation.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using OrchardCore.Modules;

namespace CrestApps.OrchardCore.Taxation;

[Feature(TaxationConstants.Feature.Taxation)]
[RequireFeatures(AIFeatureIds.Agent)]
public sealed class AIToolsStartup : StartupBase
{
    internal readonly IStringLocalizer S;

    public AIToolsStartup(IStringLocalizer<AIToolsStartup> stringLocalizer)
    {
        S = stringLocalizer;
    }

    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddAIRecordKind<TaxType>("taxType", kind => kind
            .WithTitle(S["Tax type"])
            .WithDescription(S["a kind of tax (sales tax, VAT, excise...) that tax rules name"])
            .WithPermission(TaxationPermissions.ManageTaxation)
            .UseCatalogManager<INamedCatalogManager<TaxType>>()
            .WithProjection(type => new
            {
                id = type.ItemId,
                name = type.Name,
                description = type.Description,
            })
            .WithInUseCheck(GetTypeUseAsync)
            .UseEditorReplay());
    }

    // Returns why the record cannot be deleted, or null when it can.
    private static async ValueTask<string> GetTypeUseAsync(IServiceProvider services, TaxType type, CancellationToken cancellationToken)
    {
        var rules = (await services.GetRequiredService<INamedCatalog<TaxRule>>().GetAllAsync(cancellationToken))
            .Count(rule => string.Equals(rule.TaxType, type.Name, StringComparison.OrdinalIgnoreCase));

        return rules == 0 ? null : $"It is still used by {rules} tax rule(s). Change or delete those first.";
    }
}
```

| Member | Required | What it does |
|---|---|---|
| name | yes | camelCase (`ArgumentException` otherwise). The record type must be a `CatalogItem` with a parameterless constructor. |
| `WithDescription` | yes | What a record is, read by the model to pick the kind. |
| `WithPermission` | yes | The permission the admin pages check; for writes, and for reads unless `WithReadPermission` sets another. |
| `WithProjection` | yes | The allow-listed fields `listRecords` and `getRecord` return. Never the record, its `Properties` or a secret (return `hasX = true`). |
| `WithTitle`, `WithReadPermission` | no | Short title; a separate read permission (for example **View invoices** on `estimate`). |
| `UseEditorReplay(groupId)` | no | Writes replay the admin editor (the default); give the editor group when the page uses one. |
| `ReadOnly(saveWith, deleteWith)` | no | Only listed and read. Name a dedicated tool when one writes the records, such as `.ReadOnly(saveWith: SaveContactCenterQueueTool.TheName, deleteWith: DeleteContactCenterRecordTool.TheName)`, so refusals point to it. |
| `WithSecretFields(...)` | no | Editor fields that hold a secret besides those named like one (password, secret, token, API key, connection string, private key). |
| `WithInUseCheck(...)` | no | Why a record cannot be deleted, or `null`. |
| `UseCatalogManager<TManager>()` | no | Another `ICatalogManager<T>` service, such as `INamedCatalogManager<T>`, when the admin pages use it. |
| `FindUsing`, `NewUsing`, `ListUsing`, `ValidateUsing`, `SaveUsing`, `DeleteUsing`, `CopyUsing` | no | Replace one default operation; `ListUsing` receives an `AIRecordQuery` (`Text`, `Page`, `PageSize` 20). |

A missing description, permission or projection throws `InvalidOperationException` at startup. The registered kinds are in `AIRecordKindOptions.Kinds` (by name, case-insensitive) as `AIRecordKind`; call `kind.Accept(visitor)` with an `IAIRecordKindVisitor<TResult>` to work with the typed `AIRecordKind<T>`. Writes need an editor built through `IDisplayManager<T>` and display drivers; a page that binds its own view model, or posts a list of objects, can only be read (`ReadOnly`).

Mark an editor view-model property `[SensitiveValue]` (`CrestApps.OrchardCore`) when it holds sensitive details its name does not give away, such as bank-transfer instructions: `saveRecord` and `updateSiteSettings` then only say whether it is set and never accept it. The 66 kinds the modules register today are listed in [references/record-kinds.md](references/record-kinds.md).

## Money tools

- **Preview, then act.** A tool that moves money or credit issues a single-use token from a preview tool, and the acting tool runs only with it (`previewRefund` then `refundOrder`, `previewInvoiceAction`, `previewTransactionAction`, `previewCreditNote`). Use `AIActionPreviewTokens` (`CrestApps.OrchardCore.AI.Core`): `IssueAsync(cache, purpose, scope, fingerprint, utcNow)` returns the token and its expiry (10 minutes, `Lifetime`); `TakeAsync(cache, locks, purpose, scope, token, fingerprint, utcNow)` returns `AIActionPreviewTokenResult.Taken`, `Unknown`, `Expired`, `Mismatch` or `Busy`. The purpose (such as `orders-refund-preview`) keeps tool families apart, the scope names the tenant and caller, and the fingerprint names the record, amount and currency, written the same way by both tools. The token is taken under an `IDistributedLock`, so it works once.
- **No account numbers.** Run free-text arguments (reference, note, reason) through `AIMoneyArguments.RefuseAccountNumbers(refused, texts)` (CrestApps.Core, namespace `CrestApps.Core.AI.Security`). It returns the refusal sentence, or `null`, for a 13 to 19 digit run that passes the Luhn check, a capitalized IBAN that passes mod-97, or bank wording followed by six or more digits, so references such as `Wire ref 2025-11-20-0001` pass.
- Register the acting tool `.AsExternal()` so every call asks for approval.

## Upgrading to 3.0

| Change | What to do |
|---|---|
| `AIConstants.Feature.Area` and `AIConstants.Feature.OrchardCoreAIAgent` are `[Obsolete]`. | Use `AIFeatureIds.Area` and `AIFeatureIds.Agent` (`CrestApps.OrchardCore.Abstractions`). |
| Tools and agents need **Orchard Core AI Agent** plus the module's feature. | Gate tool startups on `[RequireFeatures(AIFeatureIds.Agent)]`; hidden in-conversation tools that a live call or text adds may keep needing only the AI feature. Upgrade migration details are in `orchardcore-ai-agent`. |
| Pickers post `SelectedToolNames`. | Update overridden picker views as shown above. |
| Approval comes from the kind (CrestApps.Core `2.0.0-preview.389` and later). | Replace a bare `.RequireApproval()` with `.AsDestructive()`, `.AsExternal()` or `.AsSecurity()`; keep `.AsWrite().RequireApproval()` only for undoable changes that must always ask. |
| The Orders refund tokens moved to `AIActionPreviewTokens`. | Use it for every preview-then-act tool. |

## Tools from other sources

The catalog of the tools CrestApps.OrchardCore registers is [orchardcore-ai-agent/references/tool-catalog.md](../orchardcore-ai-agent/references/tool-catalog.md). Other tools come from elsewhere:

| Source | Tools |
|---|---|
| `CrestApps.OrchardCore.AI.WebMcp` | Tools a browser page registers on `document.modelContext`, run through the AI chat for profiles with **Allow page tools**. See [orchardcore-ai-webmcp](../orchardcore-ai-webmcp/SKILL.md) |
| `CrestApps.OrchardCore.AI.Memory` | Search, list, save, and remove user memories (authenticated users with memory enabled). See `orchardcore-ai-memory`. |
| `CrestApps.OrchardCore.AI.A2A` | `listAvailableAgents`, `findAgentForTask`, `findToolsForTask`. See `orchardcore-ai-a2a-client`. |
| AI Documents features | Document, tabular, PowerPoint, Word, and PDF tools and system agents. See `orchardcore-ai-documents`. |
| Tool instances | Functions an administrator creates are tenant data, not code registrations; see `orchardcore-ai-tool-instances`. The **Workflow** source turns a workflow that starts with **AI Tool Called** into a tool (see `orchardcore-ai-conversations`). |

## Troubleshooting

| Symptom | Check |
|---|---|
| A registered tool is not in the picker | It is a system tool. Add `.Selectable()`. |
| A module's tools are not registered at all | **Orchard Core AI Agent** or the module's feature is off, or the startup lacks `[RequireFeatures(AIFeatureIds.Agent)]` on the right feature. |
| A chat interaction tool works for admins but not for a role | Grant `AccessAITool_{toolName}` (or `AccessAnyAITool`) and look for the `Warning` that lists excluded tools. |
| A tool returns "You are not allowed to use this function." | The signed-in caller lacks the permission the tool checks, or nobody is signed in (anonymous chat, background run). |
| A tool is never run from a workflow, voice call or MCP client | It asks for approval and nobody can approve there. |
| Saving a profile with many tools fails with a 400 | An overridden picker view posts every tool; post `SelectedToolNames`. |
| `saveRecord` refuses a kind | The kind is `ReadOnly`; use the tool it names, or the admin page. |
| An editor cannot see a tool in the picker | The editing user lacks `AccessAITool_{toolName}`. |
| A tool is missing for MCP clients | Only selectable tools can be exposed, they must be opted in on the MCP Server card, and **Expose all tools** leaves out Destructive and Security tools unless named. |
| A channel-only tool shows up in every chat | It is registered as a system tool. Register it `.Hidden()` and name it in `AICompletionContext.ToolNames` where it applies. |
| A tool resolves stale tenant data | Do not inject scoped services into the singleton tool; resolve them from `arguments.Services`. |
