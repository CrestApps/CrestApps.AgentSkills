---
name: crestapps-core-custom-tools
description: Skill for code-defined AI tools in CrestApps.Core 2.0. Covers implementing AIFunction tools with a JSON schema, registering them with AddCoreAITool and the AIToolBuilder (WithTitle, WithCategory, WithPurpose, WithDependency, Selectable, Hidden, RequireApproval), tool kinds (AIToolKind, AsRead, AsDestructive, AsExternal, AsSecurity), aliases for renamed tools (WithAlias), approvals (AIToolApprovalSettings, ToolApprovalPolicy), system, selectable and hidden tools, AIToolPurposes, dependencies, returning errors, the required access rule (AnonymousSafe, RequireSignedInUser, RequirePermission, RequirePolicy), IAIToolContentProvider results, custom IToolRegistryProvider sources with an AccessSubject, and how tools relate to tool instances, agents and MCP exposure. Use it when giving the model a new callable function, or troubleshooting tools that never reach the model or never run.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps.Core Custom Tools

A code-defined tool is a Microsoft.Extensions.AI `AIFunction` registered under a name. The orchestrator adds it to requests through the tool registry; the model supplies all its arguments. Use tool instances (`crestapps-core-tool-instances`) when end users configure the tool, and agents (`crestapps-core-ai-agents`) when the callable thing is a whole profile.

## Guidelines

- Inherit from `AIFunction` and override `Name`, `Description`, `JsonSchema` and `InvokeCoreAsync`.
- Register with `AddCoreAITool<TTool>(name)`. Tools are singletons. The keyed `AITool` service under the name (and `IAIToolsService.GetByNameAsync`) returns the tool wrapped in its access check; use `tool.GetService<MyTool>()` to reach the class.
- Declare exactly one access rule: `.AnonymousSafe()`, `.RequireSignedInUser()`, `.RequirePermission(...)` or `.RequirePolicy<TPolicy>()`. **A tool without a rule is never offered and never runs.** Do not check permissions in the tool itself (see `crestapps-core-tool-access`).
- A tool is a **system** tool by default (hidden from pickers, added by the orchestrator by purpose or context). Call `.Selectable()` for tools users attach to profiles, and `.Hidden()` for helper tools only explicitly configured profiles or agents may use; hidden tools stay out of picker and shared MCP listings.
- Catch failures and return a descriptive result the model can act on. Never return `null`. Call `AIToolInvocation.ReportFailure()` before you return an error as text, or the chat shows the call with a green tick; a thrown exception and a refusal of the access gate are marked by themselves.
- Purpose values are snake case strings (`content_generation`, not `ContentGeneration`); always use the `AIToolPurposes` constants.
- Resolve scoped services from `AIFunctionArguments.Services`, not from the constructor (the tool is a singleton).
- The deployment must declare `toolCalling`, or capability enforcement removes every tool from the request.
- Give every tool a kind: `.AsRead()`, `.AsWrite()`, `.AsDestructive()`, `.AsExternal()` or `.AsSecurity()`. A `Destructive`, `External` or `Security` tool requires a person's approval without `.RequireApproval()`, and a tool that requires an approval is never exposed over the MCP server or WebMCP. `ExposeAllTools` also leaves out tools without a kind (see [Tool Kinds](#tool-kinds)).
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
        .AnonymousSafe()
        .Selectable();
```

| Builder method | Use |
|---|---|
| `.WithTitle(...)` | UI title (defaults to the name) |
| `.WithDescription(...)` | Description (defaults to the name) |
| `.WithCategory(...)` | UI grouping |
| `.WithPurpose(...)` | Purpose tag: `AIToolPurposes.DocumentProcessing` (`document_processing`), `ContentGeneration` (`content_generation`), `DataSourceSearch` (`data_source_search`), `Memory` (`memory`), and the framework's own `McpInvoke` (`mcp_invoke`, only with MCP connections) and `AgentDiscovery` (`agent_discovery`, only with A2A connections or named agents) |
| `.WithDependency(...)` / `.WithDependencies(...)` | Tools added automatically when this one is selected |
| `.WithoutDependency(...)` / `.WithoutDependencies(...)` | Remove registered dependencies |
| `.Selectable()` | User-assignable |
| `.Hidden()` | Only for profiles or agents that name it |
| `.RequireApproval()` | A person approves each call before it runs (`AIToolDefinitionEntry.RequiresApproval`); `.RequireApproval(false)` lets a tool of an approval kind run without asking. The explicit call wins over the kind, whichever is called first |
| `.AsRead()` / `.AsWrite()` / `.AsDestructive()` / `.AsExternal()` / `.AsSecurity()` / `.WithKind(AIToolKind)` | What the tool does (`AIToolDefinitionEntry.Kind`, `ToolRegistryEntry.Kind`) |
| `.AnonymousSafe()` / `.RequireSignedInUser()` / `.RequirePermission(requirement)` / `.RequirePolicy<TPolicy>()` | Who may be offered and call the tool (`AIToolDefinitionEntry.AccessRule`). Exactly one; a second throws |
| `.WithAlias(name, grantsAccess: false)` / `.WithAliases(...)` | Earlier names that keep resolving to this tool |

`AddCoreAIToolServices<TTool>(name)` registers the singleton and keyed service without a definition, for tools resolved only in code.

## Tool Example

```csharp
using System.Text.Json;
using CrestApps.Core.AI.Tooling;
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
            AIToolInvocation.ReportFailure();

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
            AIToolInvocation.ReportFailure();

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
        .RequirePermission(new ManageOrdersRequirement())
        .Selectable();

builder.Services
    .AddCoreAITool<GetOrderSchemaTool>("get_order_schema")
        .WithDescription("Returns the fields an order needs.")
        .AsRead()
        .RequirePermission(new ManageOrdersRequirement())
        .Hidden();
```

`ManageOrdersRequirement` stands for the application's own `IAuthorizationRequirement`. A dependency is offered only when its own rule lets the caller use it. Profiles store only the top-level name. Missing dependencies are ignored, and shared or circular graphs are deduplicated.

## Tool Kinds

| Kind | Builder | Meaning | Requires approval | Exposed over MCP and WebMCP |
|---|---|---|---|---|
| `Unspecified` | (none) | Says nothing about what the tool does | Only with `.RequireApproval()` | Only when `Tools` names it |
| `Read` | `.AsRead()` | Returns data, changes nothing | No | With `ExposeAllTools` or when named |
| `Write` | `.AsWrite()` | Creates or changes data that can be changed back | No | With `ExposeAllTools` or when named |
| `Destructive` | `.AsDestructive()` | Deletes data or cannot be undone | Yes | Only with `.RequireApproval(false)` and when `Tools` names it |
| `External` | `.AsExternal()` | Sends something outside (email, SMS, call, webhook), calls a paid service, moves money | Yes | Only with `.RequireApproval(false)` |
| `Security` | `.AsSecurity()` | Changes access, sign-in, secrets, or what code or templates run | Yes | Only with `.RequireApproval(false)` and when `Tools` names it |

```csharp
builder.Services
    .AddCoreAITool<ListOrdersTool>("listOrders")
        .AsRead()
        .RequirePermission(new ManageOrdersRequirement())
        .Selectable();

builder.Services
    .AddCoreAITool<DeleteOrderTool>("deleteOrder")
        .AsDestructive()
        .RequirePermission(new ManageOrdersRequirement())
        .Selectable();
```

- A tool that requires an approval is never exposed to MCP clients or browser agents, even when `Tools` names it, because nobody can be asked. `AIToolKindExtensions.RequiresApproval(kind)` and `AIToolExposureExtensions.IsExposedToDirectClients` give these rules in code.
- The MCP server lists each tool with the MCP annotations of its kind (`readOnlyHint`, `destructiveHint`, `openWorldHint`); WebMCP gives a `kind` value per tool. A tool without a kind has no annotations.
- An approval is a confirmation for the person in the chat, not an access check.

## Tools That Need Approval

A tool requires an approval when its registration calls `.RequireApproval()`, or its kind is `Destructive`, `External` or `Security` and it does not call `.RequireApproval(false)`.

```csharp
builder.Services
    .AddCoreAITool<SendInvoiceTool>(SendInvoiceTool.TheName)
        .WithDescription("Emails an invoice to the customer.")
        .AsExternal()
        .RequireSignedInUser()
        .Selectable();
```

- `DefaultToolMaterializer` reads `ToolRegistryEntry.RequiresApproval`. When `ToolMaterializationOptions.SupportsToolApproval` is `true` (an AG-UI chat run, where `AIChatResponseHandler` sets `AICompletionContextKeys.ToolApprovalSupported`), the tool is wrapped in Microsoft.Extensions.AI's `ApprovalRequiredAIFunction`: the run pauses with an interrupt and the chat shows **Allow** and **Deny**. Inside an agent, the agent pauses and the assistant's run asks (see `crestapps-core-ai-agents` and `crestapps-core-ag-ui`).
- When `SupportsToolApproval` is `false` (the text-only `SendMessage` stream, chat interactions, realtime sessions, workflows, SMS and voice channels, post-session processing, an agent an MCP client calls, the Claude and Copilot orchestrators, background work), the model still sees the tool, but it is replaced with an internal stand-in (same name and schema) whose result says the tool was not run because it needs a person's approval this conversation cannot ask for, so the model tells the user. Each one counts on `crestapps.core.ai.tool.denied` with `reason=approval`.
- A call the access gate would refuse never shows an approval card. The framework's clients do this with `ChatClientBuilder.UseToolApprovalAccessCheck()`; add it just before `UseToolInvocation()` on a chat client you build yourself.
- After **Deny** the model is told the user decided against the call and must not retry it in that reply, but may call it again when a later message asks (`ToolApprovalRequests.NotAllowedReason`; `NotAnsweredReason` when the client answered nothing).
- An approval runs only the tool it was given for (`ChatTurnToolCall.ToolIdentity`). When the name now belongs to another source, the person is asked again.
- A tool that is not an `AIFunction` and requires an approval is left out of every request, AG-UI runs included, with a warning.
- A custom `IToolRegistryProvider` sets `RequiresApproval = true` (and optionally `Kind`) on its own `ToolRegistryEntry` values. `ToolRegistryEntry.ApprovalFloor = ToolApprovalMode.EveryCall` marks a tool that no profile policy may run unasked; an explicit `.RequireApproval()` sets it, and so does an administrator's explicit `RequiresApproval` on a tool instance, an MCP connection or tool, or an A2A connection.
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
- The floor is never lowered: a tool with an approval floor (an explicit `.RequireApproval()`, `AIToolDefinitionEntry.RequiresApprovalExplicit`, or an administrator's `RequiresApproval` on a record) or a consequential WebMCP page tool always asks.
- Inside an agent the stricter side wins: `ToolApprovalPolicy.ForAgent(callerPolicy, agentPolicy)` keeps only the kinds both allow, and a caller with no profile (an MCP client) allows nothing.
- `AIProfileCompletionContextBuilderHandler` resolves the settings into a `ToolApprovalPolicy` under `AICompletionContextKeys.ToolApprovalPolicy` (`GetToolApprovalPolicy()`, `SetToolApprovalPolicy()`), passed to the materializer as `ToolMaterializationOptions.ApprovalPolicy`. Only the approval is skipped: the access gate still decides each offer and call. `ExposeAllTools` and post-session tasks ignore it.
- The sample profile editors show it as **Tool approval** in the **AI tools** section of the **Capabilities** tab, with **Ask for approval (recommended)** and **Allow all tools without asking**.

## Renaming a Tool

```csharp
builder.Services
    .AddCoreAITool<ListUsersTool>("listUsers")
        .WithAlias("searchForUsers", grantsAccess: true)
        .RequirePermission(new ViewUsersRequirement())
        .Selectable();
```

- A profile, template or chat interaction that stores `searchForUsers` gets `listUsers` (`ProfileToolRegistryProvider`). Dependencies, the MCP server and WebMCP `Tools` lists, and `IAIToolsService.GetByNameAsync` resolve the alias too.
- `grantsAccess: true` adds the alias to `AIToolDefinitionEntry.AccessAliases`; the `IAIToolAccessEvaluator.IsAuthorizedAsync(user, toolName, definition)` extension, which tool pickers use, then authorizes the tool when the evaluator authorizes its name or such an alias. Use it only for a rename. When a narrower tool is merged into a broader one, use `.WithAlias("getOrder")` alone so its grants do not reach the broader tool.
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

                // Required: an entry without an access subject is dropped with a warning.
                AccessSubject = AIToolAccessSubject.Create(
                    AIToolAccessSubjectType.CodeTool,
                    WeatherTool.TheName,
                    sourceId: "beta",
                    AIToolAccessRule.AnonymousSafe,
                    AIToolKind.Read),
                CreateAsync = services => ValueTask.FromResult(services.GetRequiredKeyedService<AITool>(WeatherTool.TheName)),
            },
        ];
    }
}
```

```csharp
builder.Services.AddScoped<IToolRegistryProvider, FeatureFlagToolRegistryProvider>();
```

`IFeatureFlags` stands for the host's own service. `IToolRegistry.GetAllAsync(context)` runs every provider and keeps the entries the access gate offers to the caller; the materializer checks again and wraps each tool in the access check. An MCP tool, A2A skill or client tool may not take the name of a tool of the application. The built-ins are `SystemToolRegistryProvider`, `ProfileToolRegistryProvider`, `AgentToolRegistryProvider`, `ToolInstanceRegistryProvider`, `SharedStateToolRegistryProvider` (`update_shared_state` when an AG-UI run shares state) and `ClientToolRegistryProvider` (an AG-UI client's frontend tools, where `AIClientToolSettings.AllowClientTools` is on), plus `McpToolRegistryProvider`, `A2AToolRegistryProvider` and `WebMcpPageToolRegistryProvider` from their packages. `ToolRegistryEntrySource` is `Local`, `McpServer`, `System` or `Agent`.

## Tool Authorization

`IAIToolAccessGate` decides which tools a request offers to its caller and whether each call runs, with the rule the tool declares, for AI sessions and chat interactions alike. The profile or interaction only says which tools a request could use. A rule says who may call the tool, not which records it returns, so domain services (or a policy) still decide each record. `IAIToolAccessEvaluator` only decides which tools a user may pick in an editor.

Tools that move money can refuse free text holding a card or bank number before they record anything:

```csharp
using CrestApps.Core.AI.Security;

var refusal = AIMoneyArguments.RefuseAccountNumbers("Nothing was recorded", reference, note);

if (refusal is not null)
{
    return refusal;
}
```

See `crestapps-core-tool-access` for policies, service identities, rules on records, and auditing.

## MCP Server Exposure

An MCP server built on CrestApps.Core publishes registered tools through its own allow-list (`ExposeAllTools` or a list of tool names) and agents through a separate `Agents`/`ExposeAllAgents` switch. Hidden tools are not listed. `ExposeAllTools` leaves out `Destructive` and `Security` tools and tools without a kind; name those in `Tools`. A tool that requires an approval is never exposed, named or not, and the access gate then keeps the tools each client may use. Each MCP tool call runs inside an `AIInvocationScope`. See `crestapps-core-mcp`.

## Upgrading Within 2.0 Previews

- A tool that requires an approval never runs where nobody can be asked. It is no longer left out of such requests: the model sees it and gets a "was not run" result, which it relays.
- Inside an agent, such a tool now asks through the assistant's AG-UI run instead of running unasked.
- **Every tool needs an access rule.** Registrations without one are never offered; see `crestapps-core-tool-access`.
- A custom `IToolRegistryProvider` sets `AccessSubject` on every entry.
- A tool that requires an approval is never exposed over MCP or WebMCP, even when named. Give a kind to tools exposed through `ExposeAllTools`.
- `GetKeyedService<AITool>(name)` returns the wrapped tool, not an instance of the class.
- Tool kinds, aliases and `AIToolApprovalSettings` are new.

## Upgrading from 1.x

- `IAIToolAccessEvaluator` no longer filters tools at run time. It only decides what a user may pick in an editor; the access gate decides offers and calls.
- `IToolRegistryProvider.GetToolsAsync` returns `Task<IReadOnlyList<ToolRegistryEntry>>`. Some published samples still show `ValueTask<IEnumerable<AIToolMetadataEntry>>`; follow the interface.
- Declare `toolCalling` on deployments; a 1.x `Chat` purpose projects to `textGeneration` only, and tools are then stripped.
