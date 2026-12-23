---
name: crestapps-core-ai-agents
description: Skill for AI agents in CrestApps.Core 2.0, specialized AIProfile records of type Agent that the primary model invokes as tools. Covers creating agent profiles with AgentMetadata availability (OnDemand or AlwaysAvailable), linking them with AgentInvocationMetadata, how AgentProxyTool runs an agent with tools disabled or through the orchestrator when AllowToolInvocation is set, the AgentInvocationDepth recursion guard, tools of an agent that require an approval and pause the agent, agents defined in code with AddAIAgent and AIAgentOptions, system agents through IAIProfileProvider including the Tabular Data, PDF, Presentation and Word agents, who may call an agent with AIAgentAccessMetadata, exposing agents to MCP clients with McpServerOptions Agents and ExposeAllAgents, and SubAgent usage labels. Use it when delegating work to sub-agents, adding a framework-managed agent, publishing an agent over MCP, or troubleshooting an agent the model does not call.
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
- Say who may call each agent with `AIAgentAccessMetadata`. An agent saved without it needs the application's default permission, and nobody may call it until one is mapped (see [Who May Call an Agent](#who-may-call-an-agent)).
- Use `OnDemand` for most agents and link them per profile. `AlwaysAvailable` agents are added to every request and cost tokens on every turn.
- By default an agent runs as one completion with tools disabled. Set `AgentMetadata.AllowToolInvocation = true` only when it needs its own tools; it then runs through its orchestrator, and agents inside it are still suppressed.
- Leave `ChatDeploymentName` empty to inherit the caller's chat deployment, or name a cheaper or more capable model for the agent.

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
agent.Put(new AIAgentAccessMetadata { Callers = AIToolCallers.SignedInUsers });

await profileManager.CreateAsync(agent);
```

`AIAgentAccessMetadata` and `AIToolCallers` are in `CrestApps.Core.AI.Tooling`.

## Who May Call an Agent

`Callers` is `Default` (the default permission `IAIToolPermissionResolver` gives for an `AgentProfile` resource), `Anyone`, `SignedInUsers` or `Permissions` (any name in `Permissions`).

- The access gate checks the rule when the agent is offered or named in the system prompt, and again in `AgentProxyTool`, whichever path reached it. A caller who may not use the agent gets the answer of a missing agent.
- An agent is of kind `External` and needs no approval itself. Its tools are offered, checked and approved for the **same caller**, so an agent never gives a caller a tool they may not use.
- An agent that names tools, none of which its caller may use, and that has no data source, documents or connections, is not offered.
- Prompt text that names your agent asks `context.OffersAgentToCallerAsync("my-agent")` on the `OrchestrationContext` first.

See `crestapps-core-tool-access` for the default permission.

## Link Agents to a Chat Profile

```csharp
chatProfile.Put(new AgentInvocationMetadata
{
    Names = ["translator", "code-reviewer"],
});

await profileManager.UpdateAsync(chatProfile);
```

The names flow to `AICompletionContext.AgentNames`; `AgentToolRegistryProvider` returns those agents plus every `AlwaysAvailable` agent as `ToolRegistryEntrySource.Agent` entries.

An agent is never offered to itself (`AgentOfferExtensions.OffersAgent`). `AICompletionContext.RunningAgentName` names the agent profile a context was built for (when an agent runs directly, such as on the sample **Test** page, and in every sub-agent run), and `AgentToolRegistryProvider`, the agent list in the system message and the A2A `listAvailableAgents` and `findAgentForTask` tools skip it through `context.IsRunningAgent(name)`, even when it is `AlwaysAvailable` or its own `AgentInvocationMetadata` names it. Inside a sub-agent the two A2A tools list no local agent. The sample profile editors also leave the edited agent out of its own **AI agents** list.

## How an Agent Runs

`AgentProxyTool` resolves the agent through `IAIProfileManager.GetAsync(AIProfileType.Agent)` and then:

- **Tools disabled (default)**: builds the agent's completion context with `IAICompletionContextBuilder`, sets `DisableTools = true`, labels usage with `AIUsagePurposes.SubAgent`, resolves `ResolveSlotAsync(AIDeploymentSlotNames.Chat, context.ChatDeploymentName)` and calls `IAICompletionService.CompleteAsync` with the prompt.
- **`AllowToolInvocation = true`**: increments `AIInvocationContext.AgentInvocationDepth`, builds an orchestration context for the agent with `AgentNames` cleared, resolves `IOrchestratorResolver.Resolve(agent.OrchestratorName)` and collects the streamed text. Tool-capable agents only run while the depth is below one, so an agent can use its tools but never call another agent.

`AgentProxyTool` adds every tool the agent's profile names to `OrchestrationContext.MustIncludeTools`, so tool scoping (over 30 tools) never drops one. The budget then applies only to the run's other tools: an agent that names 40 tools in a run of 80 gets its 40 plus the 20 best of the rest. Tool instances, MCP connections and A2A connections are scoped as before. Keep an agent's tools to what its job needs, because each definition is sent with every request.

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

## Agents Defined in Code

Describe a specialist agent that profiles pick with `AddAIAgent` (namespace `CrestApps.Core.AI.Agents`):

```csharp
using CrestApps.Core.AI.Agents;
using CrestApps.Core.AI.Tooling;

builder.Services.AddAIAgent("inventory-agent", agent =>
{
    agent.DisplayText = "Inventory agent";
    agent.Description = "Looks up stock and moves it between locations. Hand it any job about stock levels.";
    agent.Instructions = "Find the item and both locations with listStockItems before you call transferStock.";
    agent.Callers = AIToolCallers.SignedInUsers;
    agent.AddTools("listStockItems", "adjustStock", "transferStock");
    agent.AddSupportingTools("searchContent");
});
```

- `AddCoreAIServices()` lists each as an `OnDemand` agent profile with `AllowToolInvocation = true`, `Source = "Code"` and item id `code-agent-{name}`. A stored profile with the same name wins.
- The name holds only letters, digits, `-` and `_`; anything else throws. Profiles store it, so never change it.
- An agent without a `Description`, or with none of its `AddTools` tools registered, is left out. `AddSupportingTools` tools never list an agent by themselves. Unregistered tools are left out.
- `Callers` defaults to the default permission; `agent.Permissions.Add("...")` goes with `AIToolCallers.Permissions`.
- Calling `AddAIAgent` again with the same name configures the same agent, and `AIAgentOptions.GetOrAdd(name)` does so from options. Supporting tools count toward `MaxToolCount`; extra tools are dropped in the order the agent names them.
- `AIAgentOptions.MaxToolCount` (20; less than 1 means no limit) caps an agent's tools, and `AIAgentOptions.SharedInstructions` words the rules added after every such agent's instructions (empty leaves them out).

## System Agents

Implement `IAIProfileProvider` for a system agent, or one offered only to some chats. Return agents only when `type == AIProfileType.Agent`; stored profiles with the same name win. Set `IsSystem = true` to keep an agent read-only and out of user-facing pickers while it stays available to orchestration. The sample A2A hosts and `ExposeAllAgents` leave system agents out.

```csharp
using CrestApps.Core.AI.Models;
using CrestApps.Core.AI.Profiles;
using CrestApps.Core.AI.Tooling;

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

        // Without this the agent needs a default permission. Its tools are still checked for the caller.
        agent.Put(new AIAgentAccessMetadata { Callers = AIToolCallers.Anyone });

        return ValueTask.FromResult<IReadOnlyList<AIProfile>>([agent]);
    }
}
```

```csharp
builder.Services.TryAddEnumerable(ServiceDescriptor.Scoped<IAIProfileProvider, ComplianceAgentProvider>());
```

A provider can offer an agent only to one chat. The chat response handler stores the chat interaction and session in `AIInvocationScope.Current` before it builds the orchestration context, so read `AIInvocationScope.Current?.ChatInteraction` or `?.ChatSession` inside `GetProfilesAsync`.

Built-in system agents follow the same pattern, each with `AllowToolInvocation`, hidden tools and `Callers = Anyone`:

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

- Agents have their own switch; `ExposeAllTools` never exposes agents. `ExposeAllAgents` leaves out system agents (`IsSystem`), which work on a chat's documents; name one in `Agents` to expose it.
- Only agents the access gate offers to the client are listed and callable.
- An agent without a description is not listed. `AgentAvailability` is ignored here. An agent whose name collides with an exposed tool is skipped with a warning.
- The agent's own tools are not filtered by the server's tool allow-list; what it uses internally is its own configuration, limited to the tools the client may use.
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
- Only the approval is skipped then: each tool is still offered and checked for the agent's caller.

## Troubleshooting

- **The model says "I will delegate this to..." and stops**: the agent did not reach the request. Check that it has a name and description, that it is linked or `AlwaysAvailable`, and that an `IAIProfileProvider` filtering by chat reads `AIInvocationScope.Current` rather than `IHttpContextAccessor`.
- **An agent is never offered to anyone**: it stores no `AIAgentAccessMetadata` and the host maps no default permission, or the caller may use none of its tools.
- **A tool-capable agent answers without using its tools**: it ran without an invocation scope (direct calls outside a chat) or inside another agent.
- **The agent reports that a tool was not run because it needs an approval**: the run that called the agent cannot ask (`crestapps.core.ai.tool.denied`, `reason=approval`). Use the agent from an AG-UI chat on the default orchestrator, or call `.RequireApproval(false)` on a tool that may run inside agents unasked.
- **An agent created in the sample UI ignores its tools**: save it with at least one tool or connection picked so `AllowToolInvocation` is set.
- **An agent does not see itself among the agents it can call**: by design (`RunningAgentName`).
- **An agent is missing from pickers**: `AlwaysAvailable` and `IsSystem` agents are intentionally hidden from user selection.

## Upgrading Within 2.0 Previews

- Agents need an access rule or a mapped default permission, and their tools are checked for the caller.
- An agent keeps all its named tools; before, tool scoping could drop some of them.
- A tool that requires an approval no longer runs unasked inside an agent: in an AG-UI run the agent pauses and the person is asked; elsewhere the agent gets a "was not run" result.
- An agent is no longer offered to itself (`AICompletionContext.RunningAgentName`, `IsRunningAgent()`).

## Upgrading from 1.x

- `AgentProxyTool` resolves the agent deployment through the `chat` slot (`ResolveSlotAsync`) instead of `ResolveOrDefaultAsync(AIDeploymentPurpose.Chat, ...)`.
- An agent that leaves `ChatDeploymentName` empty inherits the delegating conversation's chat deployment.
- MCP tool calls now establish an invocation scope; previously tool-capable agents silently ran with tools disabled over MCP.
- Sub-agent requests are labeled `SubAgent` in usage records.
