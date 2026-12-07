---
name: crestapps-core-ai-agents
description: Skill for AI agents in CrestApps.Core 2.0, AIProfile records of type Agent that the model calls as tools. Covers AgentMetadata availability (OnDemand or AlwaysAvailable), linking with AgentInvocationMetadata, how AgentProxyTool runs an agent with or without its tools (AllowToolInvocation), agents keeping all their tools through MustIncludeTools, the AgentInvocationDepth guard, never offering an agent to itself (RunningAgentName), agent tools that require an approval, deployment inheritance, code-defined agents with AddAIAgent, AIAgentDefinition and AIAgentOptions (MaxToolCount, SharedInstructions), system agents through IAIProfileProvider (Tabular Data, PDF, Presentation, Word), chat-specific agents that read AIInvocationScope, MCP exposure with McpServerOptions Agents and ExposeAllAgents, and SubAgent usage labels. Use it when delegating work to sub-agents, defining an agent in code, publishing an agent over MCP, or troubleshooting an agent the model does not call or that loses its tools.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps.Core AI Agents

An agent is an `AIProfile` with `Type = AIProfileType.Agent`. The primary model sees each available agent as a tool that takes one `prompt` argument and returns the agent's answer. Each agent has its own system prompt, deployment and settings, so instructions do not collide.

## Guidelines

- `AddCoreAIOrchestration()` (or `AddAISuite(...)`) registers `AgentToolRegistryProvider`; nothing else is needed.
- Every agent needs a `Name` and a strong `Description`. Agents with an empty name or description are skipped, and the description is all the model (or an MCP client) has to decide with.
- Use `OnDemand` for most agents and link them per profile. `AlwaysAvailable` agents are added to every request and cost tokens on every turn.
- By default an agent runs as one completion with tools disabled. Set `AgentMetadata.AllowToolInvocation = true` only when it needs its own tools; it then runs through its orchestrator, and agents inside it are still suppressed.
- Leave `ChatDeploymentName` empty to inherit the caller's chat deployment, or name a cheaper or more capable model for the agent.
- For a specialist agent that profiles pick, use `services.AddAIAgent(name, ...)` (see [Agents Defined with AddAIAgent](#agents-defined-with-addaiagent)). Write an `IAIProfileProvider` only for system agents or agents that depend on the chat.
- Give an agent only the tools its job needs: it keeps every tool it names while it runs, and each definition is sent with every request it makes.

## Create an Agent

```csharp
using CrestApps.Core.AI.Models;
using CrestApps.Core.AI.Profiles;

var agent = await profileManager.NewAsync("translator");

agent.Type = AIProfileType.Agent;
agent.DisplayText = "Translator";
agent.Description = "Translates text between languages. Provide the target language and the text.";
agent.ChatDeploymentName = "gpt-5-mini";

agent.Put(new AIProfileMetadata { SystemMessage = "Translate faithfully. Return only the translation." });
agent.Put(new AgentMetadata { Availability = AgentAvailability.OnDemand });

await profileManager.CreateAsync(agent);
```

## Link Agents to a Chat Profile

```csharp
chatProfile.Put(new AgentInvocationMetadata
{
    Names = ["translator", "code-reviewer"],
});

await profileManager.UpdateAsync(chatProfile);
```

The names flow to `AICompletionContext.AgentNames`; `AgentToolRegistryProvider` returns those agents plus every `AlwaysAvailable` agent as `ToolRegistryEntrySource.Agent` entries.

An agent is never offered to itself. `AICompletionContext.RunningAgentName` names the agent profile a context was built for (when an agent runs directly, such as on the sample **Test** page, and in every sub-agent run), and `AgentToolRegistryProvider`, the agent list in the system message and the A2A `listAvailableAgents` and `findAgentForTask` tools skip it through `context.IsRunningAgent(name)`, even when it is `AlwaysAvailable` or its own `AgentInvocationMetadata` names it. Inside a sub-agent the two A2A tools list no local agent. The sample profile editors also leave the edited agent out of its own **AI Agents** list.

## How an Agent Runs

`AgentProxyTool` resolves the agent through `IAIProfileManager.GetAsync(AIProfileType.Agent)` and then:

- **Tools disabled (default)**: builds the agent's completion context with `IAICompletionContextBuilder`, sets `DisableTools = true`, labels usage with `AIUsagePurposes.SubAgent`, resolves `ResolveSlotAsync(AIDeploymentSlotNames.Chat, context.ChatDeploymentName)` and calls `IAICompletionService.CompleteAsync` with the prompt.
- **`AllowToolInvocation = true`**: increments `AIInvocationContext.AgentInvocationDepth`, builds an orchestration context for the agent with `AgentNames` cleared, adds every tool the agent's profile names to `OrchestrationContext.MustIncludeTools` (see [An Agent Keeps All Its Tools](#an-agent-keeps-all-its-tools)), resolves `IOrchestratorResolver.Resolve(agent.OrchestratorName)` and collects the streamed text. Tool-capable agents only run while the depth is below one, so an agent can use its tools but never call another agent.

A missing agent or a failure returns a descriptive message to the primary model instead of throwing. Without an `AIInvocationScope` the depth is unknown and the agent runs with tools disabled.

The MVC and Blazor sample agent editors set `AllowToolInvocation` from the **Capabilities** tab: on when at least one tool, tool instance, MCP connection or A2A connection is picked, off when none is.

```csharp
agent.Put(new AgentMetadata
{
    Availability = AgentAvailability.OnDemand,
    AllowToolInvocation = true,
});

agent.Put(new FunctionInvocationMetadata { Names = ["query-orders"] });
```

### An Agent Keeps All Its Tools

The default orchestrator scopes a run with more tools than `DefaultOrchestratorOptions.ScopingThreshold` (30) to the `InitialToolCount` (20) tools that best match the task, plus `OrchestrationContext.MustIncludeTools` (see `crestapps-core-orchestration`). `AgentProxyTool` puts every name in the agent's `FunctionInvocationMetadata.Names` (resolved to current tool names) into `MustIncludeTools`, unless tools are off for the run, so a tool the agent needs is never dropped because its words don't match the task.

- An agent with more tools than the budget keeps all of them; the budget applies only to the run's other tools (system tools, tool instances, MCP tools). An agent that names 40 tools in a run of 80 gets its 40 plus the 20 best of the rest.
- The rule is the same for stored agents, agents defined with `AddAIAgent` and system agents.
- Only names are kept in scope. A tool the tool registry does not return for the agent is never added, and `DefaultToolMaterializer` still checks access.
- Tool instances, MCP connections and A2A connections the agent picks are scoped as before.

## Agents Defined with AddAIAgent

`services.AddAIAgent(name, agent => ...)` (namespace `CrestApps.Core.AI.Agents`, package `CrestApps.Core.AI.Abstractions`) describes a specialist agent without a provider of your own. `AddCoreAIServices()` registers the internal `CodeDefinedAIAgentProvider`, which lists each agent as an On demand agent profile that profiles can pick.

```csharp
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

public sealed class TransferStockTool : AIFunction
{
    public const string TheName = "transferStock";

    private static readonly JsonElement _jsonSchema = JsonSerializer.Deserialize<JsonElement>("""
    {
      "type": "object",
      "required": ["sku", "fromLocationId", "toLocationId", "quantity"],
      "properties": {
        "sku": { "type": "string" },
        "fromLocationId": { "type": "string", "description": "A location id from listStockItems." },
        "toLocationId": { "type": "string", "description": "A location id from listStockItems." },
        "quantity": { "type": "integer", "minimum": 1 }
      },
      "additionalProperties": false
    }
    """);

    public override string Name => TheName;

    public override string Description => "Moves stock of one item from one location to another.";

    public override JsonElement JsonSchema => _jsonSchema;

    protected override async ValueTask<object> InvokeCoreAsync(
        AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        var inventory = arguments.Services.GetRequiredService<IInventoryService>();

        // Read and validate the arguments, then move the stock with the application's own service.
        return await inventory.TransferAsync(arguments, cancellationToken);
    }
}
```

```csharp
using CrestApps.Core.AI.Agents;

builder.Services
    .AddCoreAITool<ListStockItemsTool>("listStockItems")
        .AsRead()
        .Hidden();

builder.Services
    .AddCoreAITool<TransferStockTool>(TransferStockTool.TheName)
        .WithTitle("Transfer Stock")
        .AsWrite()
        .Hidden();

builder.Services.AddAIAgent("inventory-agent", agent =>
{
    agent.DisplayText = "Inventory Agent";
    agent.Description = "Looks up stock and moves it between locations. Hand it any job about stock levels.";
    agent.Instructions = "Find the item and both locations with listStockItems before you call transferStock.";
    agent.AddTools("listStockItems", TransferStockTool.TheName);
    agent.AddSupportingTools("findWarehouse"); // the host's search tool, which other agents carry too
});
```

`IInventoryService` and `ListStockItemsTool` stand for the application's own code. `.Hidden()` keeps the tools out of the tool picker and out of profiles that do not name them.

Each agent becomes an `AIProfile` with:

- `Type = AIProfileType.Agent`, `Source = "Code"`, item id `code-agent-{name}`, and `DisplayText` (the name when blank);
- `AgentMetadata` with `Availability = AgentAvailability.OnDemand` and `AllowToolInvocation = true`, so it shows in agent pickers and runs only for profiles that name it in `AgentInvocationMetadata`;
- `FunctionInvocationMetadata.Names` set to its tools that have a definition (registered with `AddCoreAITool`), under their current names;
- a system message made of a line that introduces the agent, its `Instructions`, and `AIAgentOptions.SharedInstructions`.

Rules:

- The name is letters, digits, `-` and `_` only, because the model calls the agent by it as a tool (`AIAgentDefinition.IsValidName`). Any other character throws an `ArgumentException` when `AIAgentOptions` is first built, not at the `AddAIAgent` call.
- Profiles store the agents they pick by name, so never rename one. Calling `AddAIAgent` again with the same name configures the same agent, and a stored profile with the same name wins.
- An agent is left out when it has no `Description`, or when none of its own tools (`AddTools`) is registered. Supporting tools alone never list an agent. Name tools from other packages as strings; one whose package is not registered is simply skipped.
- `AddSupportingTools` also adds the tools to `ToolNames`, so they count toward `MaxToolCount`.

`AIAgentOptions` holds the agents (`Agents`, `GetOrAdd(name)`) and two shared settings:

| Option | Default | What it does |
|---|---|---|
| `MaxToolCount` | `AIAgentOptions.DefaultMaxToolCount` (20) | Most tools an agent carries; extra tools are dropped in the order the agent names them. Less than 1 means no limit |
| `SharedInstructions` | `AIAgentOptions.DefaultSharedInstructions` | Rules added after each agent's own instructions: look things up before changing them, do only what the job asks, say when a tool isn't available here, report refusals as they are, sum up with names and ids. An empty string leaves them out |

```csharp
builder.Services.Configure<AIAgentOptions>(options =>
{
    options.MaxToolCount = 25;
    options.SharedInstructions = """
        How you work:
        - When part of the job needs a tool you don't have, say that this part isn't available on this site.
        """;
});
```

## Agent Providers and System Agents

Implement `IAIProfileProvider` for agents `AddAIAgent` cannot describe, such as system agents or agents offered to one chat. Return agents only when `type == AIProfileType.Agent`; stored profiles with the same name win. Set `IsSystem = true` to keep an agent read-only and out of user-facing pickers while it stays available to orchestration and the A2A host.

```csharp
using CrestApps.Core.AI.Models;
using CrestApps.Core.AI.Profiles;

public sealed class ComplianceAgentProvider : IAIProfileProvider
{
    public ValueTask<IReadOnlyList<AIProfile>> GetProfilesAsync(
        AIProfileType type,
        CancellationToken cancellationToken = default)
    {
        if (type != AIProfileType.Agent)
        {
            return ValueTask.FromResult<IReadOnlyList<AIProfile>>([]);
        }

        var agent = new AIProfile
        {
            Type = AIProfileType.Agent,
            Name = "compliance-checker",
            DisplayText = "Compliance Checker",
            Description = "Checks a draft reply against the company's compliance rules and lists violations.",
        };

        agent.Put(new AIProfileMetadata { SystemMessage = "List every rule the draft breaks, or say it is compliant." });
        agent.Put(new AgentMetadata
        {
            Availability = AgentAvailability.AlwaysAvailable,
            IsSystem = true,
        });

        return ValueTask.FromResult<IReadOnlyList<AIProfile>>([agent]);
    }
}
```

```csharp
builder.Services.TryAddEnumerable(ServiceDescriptor.Scoped<IAIProfileProvider, ComplianceAgentProvider>());
```

A provider can offer an agent only to one chat. The chat response handler stores the chat interaction and session in `AIInvocationScope.Current` before it builds the orchestration context, so read `AIInvocationScope.Current?.ChatInteraction` or `?.ChatSession` inside `GetProfilesAsync`.

Built-in system agents follow the same pattern, each with `AllowToolInvocation` and hidden tools:

| Agent | Name | Registered by | Disable with |
|---|---|---|---|
| Tabular Data Agent | `tabular-data-agent` | document processing | |
| PDF Agent | `pdf-agent` | `AddPdf()` on the document processing builder | `PdfAgentOptions.Enabled = false` |
| Presentation Agent | `presentation-agent` | `AddOpenXml()` | `PresentationAgentOptions.Enabled = false` |
| Word Agent | `word-agent` | `AddWord()` | `WordAgentOptions.Enabled = false` |

## Agents as MCP Server Tools

An MCP server built with CrestApps.Core can publish agents as callable tools, one per allow-listed agent, named after the agent, described by its description, taking a single `prompt`.

```csharp
using CrestApps.Core.AI.Mcp.Models;

builder.Services.Configure<McpServerOptions>(options =>
{
    options.Agents = ["translator", "compliance-checker"];
    // or options.ExposeAllAgents = true;
});
```

- Agents have their own switch; `ExposeAllTools` never exposes agents.
- An agent without a description is not listed. `AgentAvailability` is ignored here. An agent whose name collides with an exposed tool is skipped with a warning.
- The agent's own tools are not filtered by the server's tool allow-list; what it uses internally is its own configuration.
- Each MCP tool call runs inside an `AIInvocationScope`, so `AllowToolInvocation` agents get their tools and citation-emitting tools register their citations.

- An agent reached over MCP gets a "was not run" result for its tools that require an approval, even when its profile runs them without asking (an MCP client is not a calling profile).

See `crestapps-core-mcp` for the server setup itself.

## Tools of an Agent That Require an Approval

A tool registered with `.RequireApproval()` or as `Destructive`, `External` or `Security` keeps that requirement inside an agent:

| The run that calls the agent | When the agent calls such a tool |
|---|---|
| Can ask (an AG-UI chat run on the default orchestrator) | The agent pauses and the assistant's run ends with an interrupt naming the agent, the tool and its arguments. **Allow** continues the agent where it stopped and the tool runs; **Deny** continues it with a refusal. Earlier calls are not repeated |
| Cannot ask (the `SendMessage` stream, a chat interaction, realtime, an MCP client, background work, the Claude or Copilot orchestrator) | The tool does not run; the agent's model gets a "was not run" result and reports it |

- `AgentProxyTool` lets the agent's run ask only when its caller can (`AgentToolApprovals`); otherwise it removes `AICompletionContextKeys.ToolApprovalSupported` from the agent's context. A kept run is continued even when the resuming run cannot ask, so earlier calls never repeat. The paused run is kept in `ChatTurnToolActivity.AgentRuns`; see `crestapps-core-ag-ui` for the events and stored state.
- A profile's `AIToolApprovalSettings` lets such a tool run unasked inside an agent only when both the agent's profile and the calling profile allow its kind (`ToolApprovalPolicy.ForAgent`). An explicit `.RequireApproval()` always asks.
- An agent's tools follow the agent, not the person who reaches it, so control who can use an agent that runs its tools without asking.

## Troubleshooting

- **The model says "I will delegate this to..." and stops**: the agent did not reach the request. Check that it has a name and description, that it is linked or `AlwaysAvailable`, and that an `IAIProfileProvider` filtering by chat reads `AIInvocationScope.Current` rather than `IHttpContextAccessor`.
- **A tool-capable agent answers without using its tools**: it ran without an invocation scope (direct calls outside a chat) or inside another agent.
- **The agent reports that a tool was not run because it needs an approval**: the run that called the agent cannot ask (`crestapps.core.ai.tool.denied`, `reason=approval`). Use the agent from an AG-UI chat on the default orchestrator, or call `.RequireApproval(false)` on a tool that may run inside agents unasked.
- **An agent created in the sample UI ignores its tools**: save it with at least one tool or connection picked so `AllowToolInvocation` is set.
- **An agent does not see itself among the agents it can call**: by design (`RunningAgentName`).
- **An agent is missing from pickers**: `AlwaysAvailable` and `IsSystem` agents are intentionally hidden from user selection. An `AddAIAgent` agent is left out when it has no `Description` or none of its own tools has a definition (a tool registered only with `AddCoreAIToolServices` has none).
- **An agent's requests carry many tool definitions**: the agent keeps every tool it names. Remove tools its job does not need, or split it into narrower agents.

## Upgrading Within 2.0 Previews

- A tool that requires an approval no longer runs unasked inside an agent: in an AG-UI run the agent pauses and the person is asked; elsewhere the agent gets a "was not run" result.
- An agent is no longer offered to itself (`AICompletionContext.RunningAgentName`, `IsRunningAgent()`).
- An agent run with more tools than `ScopingThreshold` now sends every tool the agent's profile names plus up to `InitialToolCount` others, where it sent at most `InitialToolCount` plus the run's must-include tools. Agents made in an editor are affected too, and their requests use more tokens.
- `AddAIAgent`, `AIAgentDefinition` and `AIAgentOptions` are new; hosts that built specialist agents with their own `IAIProfileProvider` can move them to `AddAIAgent`.

## Upgrading from 1.x

- `AgentProxyTool` resolves the agent deployment through the `chat` slot (`ResolveSlotAsync`) instead of `ResolveOrDefaultAsync(AIDeploymentPurpose.Chat, ...)`.
- An agent that leaves `ChatDeploymentName` empty inherits the delegating conversation's chat deployment.
- MCP tool calls now establish an invocation scope; previously tool-capable agents silently ran with tools disabled over MCP.
- Sub-agent requests are labeled `SubAgent` in usage records.
