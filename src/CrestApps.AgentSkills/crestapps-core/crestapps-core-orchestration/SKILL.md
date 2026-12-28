---
name: crestapps-core-orchestration
description: Skill for the default CrestApps.Core 2.0 orchestration pipeline. Covers AddCoreAIOrchestration and AddAISuite registration, IOrchestrator ExecuteStreamingAsync, IOrchestratorResolver and OrchestratorOptions DefaultOrchestratorName, building an OrchestrationContext with IOrchestrationContextBuilder, the tool registry and its providers (system, profile, agent and tool instance tools), tool materialization with approvals, agents that pause for an approval, progressive tool scoping with DefaultOrchestratorOptions ScopingThreshold and PlanningThreshold, the utility-deployment planning call with its model parameters, chat-slot deployment resolution, preemptive RAG with DefaultOrchestratorSettings, built-in system tools, registering a custom orchestrator with AddOrchestrator, and error handling. Use it when running orchestrated chat in a host, writing a custom orchestrator, or tuning how many tools reach the model.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps.Core Orchestration

The orchestrator is the agentic loop: it builds context from the profile, scopes tools, runs preemptive retrieval, calls the model with function invocation, and streams the answer. `DefaultOrchestrator` (name `"default"`) is registered by `AddCoreAIOrchestration()`; Claude (`"anthropic"`) and Copilot (`"copilot"`) are alternatives.

## Guidelines

- Register orchestration through `AddAISuite(...)` or `AddCoreAIOrchestration()`.
- Build the context with `IOrchestrationContextBuilder.BuildAsync(resource, configure, cancellationToken)` instead of filling `OrchestrationContext` by hand; the handlers add the system message, tools, documents, RAG and security preamble.
- Resolve orchestrators with `IOrchestratorResolver.Resolve(name)`. An empty or unknown name falls back to `OrchestratorOptions.DefaultOrchestratorName`.
- Let the orchestrator scope large tool sets; do not hand-pick tools per request.
- The chat deployment is resolved through the `chat` slot and planning runs on the utility deployment (falling back to chat). See `crestapps-core-ai-runtime`.

## Registration

```csharp
builder.Services.AddCrestAppsCore(crestApps => crestApps
    .AddAISuite(ai => ai
        .AddOpenAI()
    )
);
```

Raw form:

```csharp
builder.Services
    .AddCoreAIServices()
    .AddCoreAIOrchestration()
    .AddCoreAIOpenAI();
```

## Run an Orchestrated Turn

```csharp
using CrestApps.Core.AI.Models;
using CrestApps.Core.AI.Orchestration;
using Microsoft.Extensions.AI;

public sealed class ProfileChatService
{
    private readonly IOrchestrationContextBuilder _contextBuilder;
    private readonly IOrchestratorResolver _orchestratorResolver;

    public ProfileChatService(
        IOrchestrationContextBuilder contextBuilder,
        IOrchestratorResolver orchestratorResolver)
    {
        _contextBuilder = contextBuilder;
        _orchestratorResolver = orchestratorResolver;
    }

    public async IAsyncEnumerable<string> StreamAsync(
        AIProfile profile,
        string userMessage,
        IList<ChatMessage> history,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var context = await _contextBuilder.BuildAsync(
            profile,
            ctx =>
            {
                ctx.UserMessage = userMessage;
                ctx.ConversationHistory = history;
            },
            cancellationToken);

        var orchestrator = _orchestratorResolver.Resolve(profile.OrchestratorName);

        await foreach (var update in orchestrator.ExecuteStreamingAsync(context, cancellationToken))
        {
            if (!string.IsNullOrEmpty(update.Text))
            {
                yield return update.Text;
            }
        }
    }
}
```

There is no separate non-streaming API; collect the updates when you need the full text. The built-in chat hubs go through `IChatResponseHandler` (see `crestapps-core-response-handlers`), which also sets `AIInvocationScope` for tools and agents; code that calls the orchestrator directly should wrap the call in `using var scope = AIInvocationScope.Begin();` when it uses tool-capable agents or citation tools.

## Key Services

| Service | Purpose |
|---|---|
| `IOrchestrator` | `Name` and `ExecuteStreamingAsync(OrchestrationContext, CancellationToken)` returning `IAsyncEnumerable<ChatResponseUpdate>` |
| `IOrchestratorResolver` | `Resolve(orchestratorName)` with fallback to the default |
| `IOrchestrationContextBuilder` | Runs `IOrchestrationContextBuilderHandler`s |
| `IToolRegistry` | `GetAllAsync(AICompletionContext, CancellationToken)` merges every `IToolRegistryProvider` and keeps the entries the access gate offers to the caller. An entry without an `AccessSubject` is dropped |
| `IAIToolsService` | Resolve a registered keyed `AITool` by name |
| `IChatResponseHandlerResolver` | Pick the response handler for a session or interaction |

Tool registry providers: `SystemToolRegistryProvider`, `ProfileToolRegistryProvider`, `AgentToolRegistryProvider`, `SharedStateToolRegistryProvider` (`update_shared_state` when an AG-UI run shares state), `ClientToolRegistryProvider` (an AG-UI client's frontend tools), and `ToolInstanceRegistryProvider` when tool instances are enabled. Built-in orchestration handlers: `CompletionContextOrchestrationHandler`, `PreemptiveRagOrchestrationHandler`, `RealtimeRagGuidanceHandler`, `AIToolExecutionContextOrchestrationHandler`, `SecurityPromptOrchestrationHandler`, `ClientContextOrchestrationHandler` (AG-UI page context and shared state in the system message, as data), plus data source, memory and document handlers from their features.

`IToolMaterializer` (`DefaultToolMaterializer`) turns registry entries into `AITool` instances with `ToolMaterializationOptions`: `SupportsToolApproval`, set from `AICompletionContextKeys.ToolApprovalSupported`, and `ApprovalPolicy`, from `AICompletionContextKeys.ToolApprovalPolicy`.

- Every tool is checked by the access gate again and wrapped so each call is checked, outside the approval wrapper (see `crestapps-core-tool-access`).
- An entry whose `RequiresApproval` is set (an explicit `.RequireApproval()` or a `Destructive`, `External` or `Security` kind) is wrapped in `ApprovalRequiredAIFunction` when the caller can ask, and replaced with an internal stand-in (same name and schema) that returns a "was not run" message when it cannot, so realtime sessions, the Claude and Copilot orchestrators, chat interactions and background work never run it unasked. A non-`AIFunction` approval tool is left out of every request.
- A kind the profile's `ToolApprovalPolicy` lets run without asking is wrapped so that it logs and counts each call; a tool with an `ApprovalFloor` always asks.
- In an AG-UI run, the default orchestrator also pauses agents on their approval tools: `AgentProxyTool` keeps the agent's run, and the orchestrator adds a `ToolApprovalRequestContent` per waiting call (with `AgentToolApprovalProperties`) at the end of the stream. See `crestapps-core-ag-ui` and `crestapps-core-ai-agents`.
- `AgentToolRegistryProvider` and the system message's agent list skip `AICompletionContext.RunningAgentName`, so an agent is never offered to itself.
- `ProfileToolRegistryProvider`, `DefaultToolRegistry` and `ExpandToolNames` resolve stored tool aliases to the current name.

Built-in system tools: `GenerateImageTool` and `GenerateChartTool` (purpose `content_generation`) and `CurrentDateTimeTool` (selectable, category Utilities).

## Progressive Tool Scoping

| Tool count | Behavior |
|---|---|
| At or below `ScopingThreshold` (30) | All tools are passed through |
| Above that, at or below `PlanningThreshold` (100), no MCP tools | Token relevance scoring against the latest user and assistant messages; top `InitialToolCount` (20) plus must-include tools |
| Above `PlanningThreshold`, or any MCP tools | A planning call on the utility deployment, then relevance scoring |

`OrchestrationContext.MustIncludeTools` are always kept on top of the budget: knowledge base search, tool dependencies, and every tool an agent's profile names while the agent runs. Scoping and planning only see tools the gate offers the caller.

If planning fails, the orchestrator logs a warning and still scopes by the user message and recent conversation. Planning resolves the utility deployment with `ResolveUtilityOrDefaultAsync`, applies `UseDefaultResilience()` and the utility model parameters (`UseModelParameters(..., AIDeploymentParameterScope.Utility)`), and is labeled `AIUsagePurposes.Planning` in usage records.

```csharp
builder.Services.Configure<DefaultOrchestratorOptions>(options =>
{
    options.InitialToolCount = 20;
    options.ScopingThreshold = 30;
    options.PlanningThreshold = 100;
    options.MaxExpansionRounds = 3;
    options.MaxToolCount = 30;
    options.PlanningHistoryMessageCount = 10;
});

builder.Services.Configure<DefaultOrchestratorSettings>(settings =>
{
    settings.EnablePreemptiveRag = true;
});
```

The tool-calling loop iteration cap comes from `DefaultAIOptions.MaximumIterationsPerRequest` (default 30, absolute cap `AbsoluteMaximumIterationsPerRequest` 100), which a site can override through `GeneralAIOptions` (`OverrideMaximumIterationsPerRequest`, `MaximumIterationsPerRequest`, also default 30).

`DefaultAIOptions.TopP`, `FrequencyPenalty` and `PresencePenalty` default to `null`, like `Temperature` and `MaxOutputTokens`; a `null` value is not sent, so the model uses its own default. A profile's past-messages count keeps that many of the most recent messages; blank, 0 or negative keeps them all. With session memory on, the messages that fall out are summarized instead of dropped (see `crestapps-core-ai-memory`).

Site-wide `DefaultOrchestratorSettings.EnablePreemptiveRag = false` hands data-source and document retrieval to the search tools, but preemptive memory retrieval follows its own `GeneralAIOptions.EnablePreemptiveMemoryRetrieval` switch. An `IPreemptiveRagHandler` with its own switch returns `true` from `RunsWhenPreemptiveRagIsDisabled`. Data-source search instructions are no longer added to a prompt with no data source or document to search.

## Custom Orchestrator

```csharp
using System.Runtime.CompilerServices;
using CrestApps.Core.AI.Completions;
using CrestApps.Core.AI.Deployments;
using CrestApps.Core.AI.Models;
using CrestApps.Core.AI.Orchestration;
using Microsoft.Extensions.AI;

public sealed class SingleShotOrchestrator : IOrchestrator
{
    public const string OrchestratorName = "single-shot";

    private readonly IAICompletionService _completionService;
    private readonly IAIDeploymentManager _deploymentManager;

    public SingleShotOrchestrator(
        IAICompletionService completionService,
        IAIDeploymentManager deploymentManager)
    {
        _completionService = completionService;
        _deploymentManager = deploymentManager;
    }

    public string Name => OrchestratorName;

    public async IAsyncEnumerable<ChatResponseUpdate> ExecuteStreamingAsync(
        OrchestrationContext context,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var deployment = await _deploymentManager.ResolveSlotAsync(
            AIDeploymentSlotNames.Chat,
            deploymentName: context.CompletionContext?.ChatDeploymentName,
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Unable to resolve a chat deployment.");

        var messages = new List<ChatMessage>(context.ConversationHistory)
        {
            new(ChatRole.User, context.UserMessage),
        };

        await foreach (var update in _completionService.CompleteStreamingAsync(
            deployment, messages, context.CompletionContext, cancellationToken))
        {
            yield return update;
        }
    }
}
```

```csharp
builder.Services.AddOrchestrator<SingleShotOrchestrator>(SingleShotOrchestrator.OrchestratorName)
    .WithTitle("Single shot");
```

A custom orchestrator that hands tools to the model takes them from `IToolRegistry`, creates them through `IToolMaterializer`, never by calling `CreateAsync` itself, and records them with `AICompletionContext.SetOfferedToolEntries()` so `findToolsForTask` can search them.

The completion context already carries the system message the handlers built, so a custom orchestrator does not add it again. Set `AIProfile.OrchestratorName` to route a profile to it.

### Take Messages During an Answer

The chat's **Send now** hands a message to an answer that works through tool calls. Orchestrators that stream through `IAICompletionService` get it for free. One that builds its own chat client adds `UseTurnSteering()` right after the function-invoking client and calls `ClaimTurnSteering` before each streaming request; without them, **Send now** stops the answer and sends the message as a new turn.

```csharp
using CrestApps.Core.AI.Orchestration;
using CrestApps.Core.AI.Tooling;
using Microsoft.Extensions.AI;

var client = new ChatClientBuilder(innerClient)
    .UseToolInvocation()
    .UseTurnSteering()
    .Build(services);

client.ClaimTurnSteering(chatOptions);
```

`UseToolInvocation()` replaces `UseFunctionInvocation()` and marks failed calls, so the chat shows them as failed (see `crestapps-core-ag-ui`).

## Errors

| Situation | Behavior |
|---|---|
| Planning failure | Logged; falls back to relevance scoring |
| No chat deployment resolves | `InvalidOperationException` |
| `OperationCanceledException` | Always rethrown |
| Provider error after retries | Propagates to the caller |
| Tool error | Returned to the model as the tool result |
| Approval-required tool, caller cannot ask | The model gets a "was not run" result; `crestapps.core.ai.tool.denied` with `reason=approval` |

## Upgrading Within 2.0 Previews

- `TopP`, `FrequencyPenalty` and `PresencePenalty` no longer default to `1`, `0` and `0`. Reasoning models (gpt-5.x and later) rejected a saved `TopP = 1` with HTTP 400. A host that set `"TopP": null` in configuration to work around it can remove that.
- `MaximumIterationsPerRequest` defaults to 30 (was 10) in `DefaultAIOptions`, `GeneralAIOptions` and `GeneralAISettings`.
- A past-messages count of 1 now keeps one message; it used to send the whole conversation, like a blank count.
- Turning off site-wide preemptive RAG no longer turns off preemptive memory retrieval.
- `ToolMaterializationOptions.EnforceListableAccess` and `User` are removed; a `null` caller is a visitor.
- A tool that requires an approval never runs in a request that cannot ask: it is replaced with a stand-in that returns a "was not run" message (it used to be left out). Inside an agent of an AG-UI run, the agent now pauses for the approval.
- A tool can end the turn after its round of tool calls: when the completion context carries `AICompletionContextKeys.ContinuesOnNextPage`, it sets `AICompletionContextKeys.EndTurnAfterToolCalls` in `AIInvocationScope.Current.Items` and terminates the function invocation loop, as `WebMcpPageToolFunction` does for `page_navigate`. A run that resumes after a tool approval (the history ends with `ToolApprovalResponseContent`) goes to the model as it is.

## Upgrading from 1.x

- The orchestrator resolves the chat deployment with `ResolveSlotAsync(AIDeploymentSlotNames.Chat, ...)` and planning with `ResolveUtilityOrDefaultAsync(...)`; custom orchestrators that used `ResolveOrDefaultAsync(AIDeploymentPurpose...)` must switch.
- Planning now honors the utility deployment's model parameters (for example a `reasoningEffort` of `None` for a reasoning utility model).
- Tools are filtered per caller by the access gate, for AI sessions and chat interactions alike.
