---
name: crestapps-core-ai-agents
description: Skill for AI agents in CrestApps.Core 2.0, specialized AIProfile records of type Agent that the primary model invokes as tools. Covers creating agent profiles with AgentMetadata availability (OnDemand or AlwaysAvailable), linking them with AgentInvocationMetadata, how AgentProxyTool runs an agent with tools disabled or through the orchestrator when AllowToolInvocation is set, the AgentInvocationDepth recursion guard, never offering an agent to itself (RunningAgentName), tools of an agent that require an approval and pause the agent, deployment inheritance and the chat slot, code-defined and system agents through IAIProfileProvider including the Tabular Data, PDF, Presentation and Word agents, chat-specific agents that read AIInvocationScope, exposing agents to MCP clients with McpServerOptions Agents and ExposeAllAgents, and SubAgent usage labels. Use it when delegating work to sub-agents, adding a framework-managed agent, publishing an agent over MCP, or troubleshooting an agent the model does not call.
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
- **`AllowToolInvocation = true`**: increments `AIInvocationContext.AgentInvocationDepth`, builds an orchestration context for the agent with `AgentNames` cleared, resolves `IOrchestratorResolver.Resolve(agent.OrchestratorName)` and collects the streamed text. Tool-capable agents only run while the depth is below one, so an agent can use its tools but never call another agent.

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

## Code-Defined and System Agents

Implement `IAIProfileProvider` for agents defined in code. Return agents only when `type == AIProfileType.Agent`; stored profiles with the same name win. Set `IsSystem = true` to keep an agent read-only and out of user-facing pickers while it stays available to orchestration and the A2A host.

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
- **An agent is missing from pickers**: `AlwaysAvailable` and `IsSystem` agents are intentionally hidden from user selection.

## Upgrading Within 2.0 Previews

- A tool that requires an approval no longer runs unasked inside an agent: in an AG-UI run the agent pauses and the person is asked; elsewhere the agent gets a "was not run" result.
- An agent is no longer offered to itself (`AICompletionContext.RunningAgentName`, `IsRunningAgent()`).

## Upgrading from 1.x

- `AgentProxyTool` resolves the agent deployment through the `chat` slot (`ResolveSlotAsync`) instead of `ResolveOrDefaultAsync(AIDeploymentPurpose.Chat, ...)`.
- An agent that leaves `ChatDeploymentName` empty inherits the delegating conversation's chat deployment.
- MCP tool calls now establish an invocation scope; previously tool-capable agents silently ran with tools disabled over MCP.
- Sub-agent requests are labeled `SubAgent` in usage records.
