---
name: crestapps-core-custom-tools
description: Skill for code-defined AI tools in CrestApps.Core 2.0. Covers implementing AIFunction tools with a JSON schema, registering them with AddCoreAITool and the AIToolBuilder (WithTitle, WithCategory, WithPurpose, WithDependency, Selectable, Hidden, RequireApproval), tool kinds (AIToolKind, AsRead, AsDestructive, AsExternal, AsSecurity), aliases for renamed tools (WithAlias), tools a person must approve and profiles that run them without asking (AIToolApprovalSettings, ToolApprovalPolicy), system, selectable and hidden tools, AIToolPurposes, dependencies, returning errors instead of throwing, IAIToolContentProvider results, custom IToolRegistryProvider sources, tool authorization with the AI Profile as the session boundary and IAIToolAccessEvaluator for Chat Interactions, and how tools relate to tool instances, agents and MCP exposure. Use it when giving the model a new callable function, controlling which tools a profile or user can reach, or troubleshooting tools that never reach the model or never run.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps.Core Custom Tools

A code-defined tool is a Microsoft.Extensions.AI `AIFunction` registered under a name. The orchestrator adds it to requests through the tool registry; the model supplies all its arguments. Use tool instances (`crestapps-core-tool-instances`) when end users configure the tool, and agents (`crestapps-core-ai-agents`) when the callable thing is a whole profile.

## Guidelines

- Inherit from `AIFunction` and override `Name`, `Description`, `JsonSchema` and `InvokeCoreAsync`.
- Register with `AddCoreAITool<TTool>(name)`. Tools are singletons, also registered as keyed `AITool` services under the name.
- A tool is a **system** tool by default (hidden from pickers, added by the orchestrator by purpose or context). Call `.Selectable()` for tools users attach to profiles, and `.Hidden()` for helper tools only explicitly configured profiles or agents may use; hidden tools stay out of picker and shared MCP listings.
- Catch failures and return a descriptive result the model can act on. Never return `null`.
- Purpose values are snake case strings (`content_generation`, not `ContentGeneration`); always use the `AIToolPurposes` constants.
- Resolve scoped services from `AIFunctionArguments.Services`, not from the constructor (the tool is a singleton).
- The deployment must declare `toolCalling`, or capability enforcement removes every tool from the request.
- Give every tool a kind: `.AsRead()`, `.AsWrite()`, `.AsDestructive()`, `.AsExternal()` or `.AsSecurity()`. A `Destructive`, `External` or `Security` tool requires a person's approval without `.RequireApproval()`, and `ExposeAllTools` of the MCP server and WebMCP leaves it out (see [Tool Kinds](#tool-kinds)).
- A tool that requires an approval runs only after a person approves the call in an AG-UI chat run. Everywhere else the model gets a "was not run" result instead (see [Tools That Need Approval](#tools-that-need-approval)).
- When you rename a tool, keep the earlier name with `.WithAlias("earlierName", grantsAccess: true)` so stored profiles, settings and grants keep working (see [Renaming a Tool](#renaming-a-tool)).

## Registration

```csharp
builder.Services
    .AddCoreAITool<WeatherTool>(WeatherTool.TheName)
        .WithTitle("Get Weather")
        .WithDescription("Returns current weather for a location.")
        .WithCategory("Utilities")
        .AsRead()
        .Selectable();
```

| Builder method | Use |
|---|---|
| `.WithTitle(...)` | UI title (defaults to the name) |
| `.WithDescription(...)` | Description (defaults to the name) |
| `.WithCategory(...)` | UI grouping |
| `.WithPurpose(...)` | Purpose tag: `AIToolPurposes.DocumentProcessing` (`document_processing`), `ContentGeneration` (`content_generation`), `DataSourceSearch` (`data_source_search`), `Memory` (`memory`) |
| `.WithDependency(...)` / `.WithDependencies(...)` | Tools added automatically when this one is selected |
| `.WithoutDependency(...)` / `.WithoutDependencies(...)` | Remove registered dependencies |
| `.Selectable()` | User-assignable |
| `.Hidden()` | Only for profiles or agents that name it |
| `.RequireApproval()` | A person approves each call before it runs (`AIToolDefinitionEntry.RequiresApproval`); `.RequireApproval(false)` lets a tool of an approval kind run without asking. The explicit call wins over the kind, whichever is called first |
| `.AsRead()` / `.AsWrite()` / `.AsDestructive()` / `.AsExternal()` / `.AsSecurity()` / `.WithKind(AIToolKind)` | What the tool does (`AIToolDefinitionEntry.Kind`, `ToolRegistryEntry.Kind`) |
| `.WithAlias(name, grantsAccess: false)` / `.WithAliases(...)` | Earlier names that keep resolving to this tool |

`AddCoreAIToolServices<TTool>(name)` registers the singleton and keyed service without a definition, for tools resolved only in code.

## Tool Example

```csharp
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

public sealed class WeatherTool : AIFunction
{
    public const string TheName = "get-weather";

    private static readonly JsonElement _jsonSchema = JsonSerializer.Deserialize<JsonElement>("""
    {
      "type": "object",
      "required": ["location"],
      "properties": {
        "location": { "type": "string", "description": "City name." },
        "units": { "type": "string", "enum": ["celsius", "fahrenheit"], "description": "Temperature units." }
      },
      "additionalProperties": false
    }
    """);

    public override string Name => TheName;

    public override string Description => "Returns current weather for a location.";

    public override JsonElement JsonSchema => _jsonSchema;

    protected override async ValueTask<object> InvokeCoreAsync(
        AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        if (!arguments.TryGetValue("location", out var raw) || raw?.ToString() is not { Length: > 0 } location)
        {
            return """{"error":"A location is required."}""";
        }

        var weatherClient = arguments.Services.GetRequiredService<IWeatherClient>();

        try
        {
            var forecast = await weatherClient.GetCurrentAsync(location, cancellationToken);

            return JsonSerializer.Serialize(new { forecast.Temperature, forecast.Condition, Location = location });
        }
        catch (HttpRequestException)
        {
            return """{"error":"The weather service is unavailable. Try again later."}""";
        }
    }
}
```

`IWeatherClient` stands for the application's own service. Arguments arrive as `JsonElement` values from most providers, so read them with `ToString()` or deserialize rather than casting to `string`.

## Dependencies

```csharp
builder.Services
    .AddCoreAITool<CreateOrderTool>("create_order")
        .WithDescription("Creates an order from validated input.")
        .WithDependency("get_order_schema")
        .AsWrite()
        .Selectable();

builder.Services
    .AddCoreAITool<GetOrderSchemaTool>("get_order_schema")
        .WithDescription("Returns the fields an order needs.")
        .AsRead()
        .Hidden();
```

Profiles store only the top-level name. Missing dependencies are ignored, and shared or circular graphs are deduplicated.

## Tool Kinds

| Kind | Builder | Meaning | Requires approval | `ExposeAllTools` includes it |
|---|---|---|---|---|
| `Unspecified` | (none) | Behaves as before kinds existed | Only with `.RequireApproval()` | Unless it requires an approval |
| `Read` | `.AsRead()` | Returns data, changes nothing | No | Yes |
| `Write` | `.AsWrite()` | Creates or changes data that can be changed back | No | Yes |
| `Destructive` | `.AsDestructive()` | Deletes data or cannot be undone | Yes | Only when `Tools` names it |
| `External` | `.AsExternal()` | Sends something outside (email, SMS, call, webhook), calls a paid service, moves money | Yes | Only when `Tools` names it, or with `.RequireApproval(false)` |
| `Security` | `.AsSecurity()` | Changes access, sign-in, secrets, or what code or templates run | Yes | Only when `Tools` names it |

```csharp
builder.Services
    .AddCoreAITool<ListOrdersTool>("listOrders")
        .AsRead()
        .Selectable();

builder.Services
    .AddCoreAITool<DeleteOrderTool>("deleteOrder")
        .AsDestructive()
        .Selectable();
```

- `AIToolKindExtensions.RequiresApproval(kind)` and `IsExposedWithAllTools(kind)` give these rules in code.
- The MCP server lists each tool with the MCP annotations of its kind (`readOnlyHint`, `destructiveHint`, `openWorldHint`); WebMCP gives a `kind` value per tool. A tool without a kind has no annotations.
- An approval is a confirmation for the person in the chat, not an access check.

## Tools That Need Approval

A tool requires an approval when its registration calls `.RequireApproval()`, or its kind is `Destructive`, `External` or `Security` and it does not call `.RequireApproval(false)`.

```csharp
builder.Services
    .AddCoreAITool<SendInvoiceTool>(SendInvoiceTool.TheName)
        .WithDescription("Emails an invoice to the customer.")
        .AsExternal()
        .Selectable();
```

- `DefaultToolMaterializer` reads `ToolRegistryEntry.RequiresApproval`. When `ToolMaterializationOptions.SupportsToolApproval` is `true` (an AG-UI chat run, where `AIChatResponseHandler` sets `AICompletionContextKeys.ToolApprovalSupported`), the tool is wrapped in Microsoft.Extensions.AI's `ApprovalRequiredAIFunction`: the run pauses with an interrupt and the chat shows **Allow** and **Deny**. Inside an agent, the agent pauses and the assistant's run asks (see `crestapps-core-ai-agents` and `crestapps-core-ag-ui`).
- When `SupportsToolApproval` is `false` (the text-only `SendMessage` stream, chat interactions, realtime sessions, workflows, SMS and voice channels, post-session processing, an agent an MCP client calls, the Claude and Copilot orchestrators, background work), the model still sees the tool, but it is replaced with an internal stand-in (same name and schema) whose result says the tool was not run because it needs a person's approval this conversation cannot ask for, so the model tells the user. Each one counts on `crestapps.core.ai.tool.denied` with `reason=approval`. `PostSessionProcessingService` and `CopilotOrchestrator` apply the same rule without the metric.
- A tool that is not an `AIFunction` and requires an approval is left out of every request, AG-UI runs included, with a warning.
- A custom `IToolRegistryProvider` sets `RequiresApproval = true` (and optionally `Kind`) on its own `ToolRegistryEntry` values. `ToolRegistryEntry.ApprovalFloor = ToolApprovalMode.EveryCall` marks a tool that no profile policy may run unasked; an explicit `.RequireApproval()` sets it.
- If work that cannot ask needs the tool, give it to an AG-UI chat, register the tool with `.RequireApproval(false)`, or let the profile run its kind without asking.

### Running a Profile's Tools Without Asking

`AIToolApprovalSettings` in `AIProfile.Settings` holds a `ToolApprovalRule` per kind name, with a `ToolApprovalMode` of `EveryCall` (the default), `OncePerSession` (reserved; asks every call for now) or `Never`.

```csharp
profile.AlterSettings<AIToolApprovalSettings>(settings =>
{
    settings.Kinds[nameof(AIToolKind.External)] = new ToolApprovalRule { Mode = ToolApprovalMode.Never };
});

// Or every approval kind (Destructive, External and Security):
profile.AlterSettings<AIToolApprovalSettings>(settings => settings.SetRunAllWithoutAsking(true));
```

- A `Never` kind runs without asking everywhere, also where nobody can be asked (voice, the Claude and Copilot orchestrators). Each call writes an Information log and counts on `crestapps.core.ai.tool.auto_approved` (`AITelemetry.ToolAutoApprovals`, tagged with the reason, `tool.kind` and `agent`).
- The floor is never lowered: a tool with an explicit `.RequireApproval()` (`AIToolDefinitionEntry.RequiresApprovalExplicit`) or a consequential WebMCP page tool always asks.
- Inside an agent the stricter side wins: `ToolApprovalPolicy.ForAgent(callerPolicy, agentPolicy)` keeps only the kinds both allow, and a caller with no profile (an MCP client) allows nothing.
- `AIProfileCompletionContextBuilderHandler` resolves the settings into a `ToolApprovalPolicy` under `AICompletionContextKeys.ToolApprovalPolicy` (`GetToolApprovalPolicy()`, `SetToolApprovalPolicy()`), passed to the materializer as `ToolMaterializationOptions.ApprovalPolicy`. Access checks are unchanged, and `ExposeAllTools` and post-session tasks ignore it.
- The sample profile editors show it as **Tool approval** in the **AI Tools** section of the **Capabilities** tab, with **Ask for approval (recommended)** and **Allow all tools without asking**.

## Renaming a Tool

```csharp
builder.Services
    .AddCoreAITool<ListUsersTool>("listUsers")
        .WithAlias("searchForUsers", grantsAccess: true)
        .Selectable();
```

- A profile, template or chat interaction that stores `searchForUsers` gets `listUsers` (`ProfileToolRegistryProvider`). Dependencies, the MCP server and WebMCP `Tools` lists, and `IAIToolsService.GetByNameAsync` resolve the alias too.
- `grantsAccess: true` adds the alias to `AIToolDefinitionEntry.AccessAliases`; the `IAIToolAccessEvaluator.IsAuthorizedAsync(user, toolName, definition)` extension then authorizes the tool when the evaluator authorizes its name or such an alias. Use it only for a rename. When a narrower tool is merged into a broader one, use `.WithAlias("getOrder")` alone so its grants do not reach the broader tool.
- Listings (`AIToolDefinitionOptions.Tools`, `GetSelectableTools()`) show the tool once, under its current name. Look up a stored name with `AIToolDefinitionOptions.TryGetTool(nameOrAlias, out var definition)`, `ResolveToolName` or `ResolveToolNames`; the keyed `AITool` service exists under the current name only.
- An alias that is the name or an alias of another tool throws an `InvalidOperationException` naming both tools when `AIToolDefinitionOptions` is first read.

## Rich Results for MCP Clients

A result that is more than text can implement `IAIToolContentProvider` (`IReadOnlyList<AIContent> ToContents()`); the MCP server maps it to content blocks (for example text plus resource links) instead of one text block. A plain string is still one text block.

## Custom Registry Provider

```csharp
using CrestApps.Core.AI.Models;
using CrestApps.Core.AI.Tooling;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

public sealed class FeatureFlagToolRegistryProvider : IToolRegistryProvider
{
    private readonly IFeatureFlags _featureFlags;

    public FeatureFlagToolRegistryProvider(IFeatureFlags featureFlags)
    {
        _featureFlags = featureFlags;
    }

    public async Task<IReadOnlyList<ToolRegistryEntry>> GetToolsAsync(
        AICompletionContext context,
        CancellationToken cancellationToken = default)
    {
        if (context is null || context.DisableTools || !await _featureFlags.IsEnabledAsync("beta-tools", cancellationToken))
        {
            return [];
        }

        return
        [
            new ToolRegistryEntry
            {
                Id = "beta:get-weather",
                Name = WeatherTool.TheName,
                Description = "Returns current weather for a location.",
                Source = ToolRegistryEntrySource.Local,
                CreateAsync = services => ValueTask.FromResult<AITool>(services.GetRequiredService<WeatherTool>()),
            },
        ];
    }
}
```

```csharp
builder.Services.AddScoped<IToolRegistryProvider, FeatureFlagToolRegistryProvider>();
```

`IFeatureFlags` stands for the host's own service. `IToolRegistry.GetAllAsync(context)` concatenates every provider; the built-ins are `SystemToolRegistryProvider`, `ProfileToolRegistryProvider`, `AgentToolRegistryProvider`, `ToolInstanceRegistryProvider`, `SharedStateToolRegistryProvider` (`update_shared_state` when an AG-UI run shares state) and `ClientToolRegistryProvider` (an AG-UI client's frontend tools), plus `McpToolRegistryProvider`, `A2AToolRegistryProvider` and `WebMcpPageToolRegistryProvider` from their packages. `ToolRegistryEntrySource` is `Local`, `McpServer`, `System` or `Agent`.

## Tool Authorization

- **AI sessions**: the AI Profile is the authorization boundary. Profile-selected tools, attached MCP connections and context-driven system tools run for any caller allowed to use the profile, including anonymous sessions. No per-user check runs at completion time; restrict who can edit profiles instead.
- **Chat Interactions**: the saved tool names are caller-controllable, so each send re-checks every **selectable** tool with `IAIToolAccessEvaluator.IsAuthorizedAsync(ClaimsPrincipal user, string toolName)` (through the alias-aware `IsAuthorizedAsync(user, toolName, definition)` extension) and drops the ones the caller may not use (one warning). System, hidden and dependency tools are not checked, and a `null` user (server-side work) skips the check. The default evaluator allows everything.

```csharp
using System.Security.Claims;
using CrestApps.Core.AI.Tooling;
using Microsoft.AspNetCore.Authorization;

public sealed class PermissionToolAccessEvaluator : IAIToolAccessEvaluator
{
    private readonly IAuthorizationService _authorizationService;

    public PermissionToolAccessEvaluator(IAuthorizationService authorizationService)
    {
        _authorizationService = authorizationService;
    }

    public async Task<bool> IsAuthorizedAsync(ClaimsPrincipal user, string toolName)
    {
        var result = await _authorizationService.AuthorizeAsync(user, toolName, "UseAITool");

        return result.Succeeded;
    }
}
```

```csharp
builder.Services.AddScoped<IAIToolAccessEvaluator, PermissionToolAccessEvaluator>();
```

The caller comes from `IUserAccessor.User` (namespace `CrestApps.Core.Security`), which prefers a principal assigned on the current async flow and falls back to `HttpContext.User`. The built-in hubs assign `Context.User` at the start of each invocation; custom hosts that run completions outside a request or hub should assign it too.

## MCP Server Exposure

An MCP server built on CrestApps.Core publishes registered tools through its own allow-list (`ExposeAllTools` or a list of tool names) and agents through a separate `Agents`/`ExposeAllAgents` switch. Hidden tools are not listed. `ExposeAllTools` leaves out `Destructive` and `Security` tools and every tool that requires an approval; naming one in `Tools` exposes it, and the client then runs it without an approval. Each MCP tool call runs inside an `AIInvocationScope`. See `crestapps-core-mcp`.

## Upgrading Within 2.0 Previews

- A tool that requires an approval never runs where nobody can be asked. It is no longer left out of such requests: the model sees it and gets a "was not run" result, which it relays.
- Inside an agent, such a tool now asks through the assistant's AG-UI run instead of running unasked.
- Tool kinds, aliases and `AIToolApprovalSettings` are new; registrations without a kind or alias behave as before.

## Upgrading from 1.x

- `FunctionInvocationAICompletionServiceHandler` no longer filters AI session tools through `IAIToolAccessEvaluator`. Keep a custom evaluator; it now governs Chat Interaction sends. It is not obsolete.
- `IToolRegistryProvider.GetToolsAsync` returns `Task<IReadOnlyList<ToolRegistryEntry>>`. Some published samples still show `ValueTask<IEnumerable<AIToolMetadataEntry>>`; follow the interface.
- Declare `toolCalling` on deployments; a 1.x `Chat` purpose projects to `textGeneration` only, and tools are then stripped.
