# Identities, Pickers and Audit

## Run Background Work as a Service Identity

```csharp
using CrestApps.Core.AI.Tooling;

public sealed class NightlyDigestJob
{
    private readonly IServiceProvider _serviceProvider;

    public NightlyDigestJob(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task RunAsync(string workflowId, CancellationToken cancellationToken)
    {
        var principal = await _serviceProvider.ResolveAIServiceIdentityAsync(
            new AIServiceIdentityContext(AIServiceIdentityKind.Workflow, _serviceProvider) { WorkflowId = workflowId },
            cancellationToken);

        // Begin the scope here, not in an async helper: the caller lives in an AsyncLocal and a value set in an
        // async method is undone when that method returns. A null principal runs the work as a visitor.
        using var caller = _serviceProvider.BeginAIServiceIdentityScope(principal);

        // Run the completion or orchestration here. Every offer and call is decided for that identity.
    }
}
```

- `AIServiceIdentityContext` also carries `ProfileId`, `ProfileName`, `SessionId`, `WorkflowInstanceId` and `Properties`.
- Post-session processing already asks for `PostSession` and never runs as the person whose request started it.
- User memory and the `user.*` context parameters of tool instances find no user while work runs for a visitor or a service identity.
- For an API-key client, `await services.GetKeyClientPrincipalAsync(new AIServiceIdentityContext(AIServiceIdentityKind.McpKey, services))` returns the mapped service identity or an unauthenticated visitor principal.
- A custom `IUserAccessor` used for background work must override `BeginScope` and keep the principal per async flow; the interface's default only sets `User` and puts it back.

## Save a Picker

`AIToolPickerSelection` replaces the saved selection only for the values the user may pick. A value they may not pick keeps its saved state and is never added:

```csharp
var toolNames = await AIToolPickerSelection.ApplyToolNamesAsync(
    toolDefinitionOptions.Value,
    accessEvaluator,
    User,
    savedToolNames: interaction.ToolNames,
    postedToolNames: model.ToolNames,
    logger,
    cancellationToken);
```

| Method | What the user may pick |
|---|---|
| `ApplyToolNamesAsync` | Selectable tools `IAIToolAccessEvaluator` allows. Without an evaluator none can be added |
| `ApplyAgentNamesAsync` | User-selectable agents the gate offers to the caller |
| `ApplyToolInstanceNamesAsync` | Tool instances the user may pick (`GetPickableToolInstanceNamesAsync` lists them) |
| `ApplyConnectionIdsAsync` | Connections every `IAIConnectionSelectionFilter` of that kind keeps |
| `Apply` | Whatever your `isPickable` function accepts |

`ChatInteractionHubBase.SaveSettings` already uses these.

## Keep an Audit Trail

```csharp
using CrestApps.Core.AI.Tooling;

public sealed class AuditTrailSink : IAIToolAuditSink
{
    private readonly IAuditTrailWriter _writer;

    public AuditTrailSink(IAuditTrailWriter writer)
    {
        _writer = writer;
    }

    public Task RecordAsync(AIToolAuditRecord record, CancellationToken cancellationToken = default)
        => _writer.WriteAsync(record.ToolName, record.Outcome.ToString(), record.Reason, record.CallerId, cancellationToken);
}

builder.Services.AddSingleton<IAIToolAuditSink, AuditTrailSink>();
```

`IAuditTrailWriter` stands for the application's own singleton-safe service.

| `AIToolAuditRecord` | Content |
|---|---|
| `ToolName`, `SubjectType`, `Kind` | The tool, its source and what it does |
| `Outcome`, `Reason` | `Succeeded`, `Failed`, `Denied` or `NotOffered`, and a short code such as `call_access`, `rejected`, `not_answered` or `cancelled` |
| `CallerTrust`, `CallerName`, `CallerId` | Who called |
| `Approval`, `Approver` | `NotRequired`, `Person` or `Policy`, and the person |
| `Path`, `EntryPath` | `AIToolCallPath` of the call and of the request (`chat`, `ag-ui`, `mcp`, `webmcp`, `a2a`, `voice`, `post-session`, `agent`) |
| `CallId`, `TraceId`, `ProfileId`, `InteractionId`, `SessionId` | Correlation |
| `Arguments` | Redacted by `AIToolAuditArguments.Redact`. Free text can still hold personal data |
| `DeniedTools`, `DeniedToolReasons`, `DeniedToolCount` | What a `NotOffered` record left out, at most 100 names |

- Set `AIToolAuditOptions.LogArgumentValues` to let the default sink log redacted values and keep a rule's own refusal reason.
- A host with its own entry point wraps it in `using var path = AIToolCallPath.Begin(AIToolCallPath.A2A);` so records say how the request came in.
- `IAIToolAccessChangeSink` receives an `AIToolAccessChangeRecord` when an administrator accepts or revokes MCP tools. Record your own rule changes to it with `AIToolAccessChangeTypes.Added`, `Changed` or `Removed`.
