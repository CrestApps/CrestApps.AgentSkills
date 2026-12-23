---
name: crestapps-core-tool-access
description: Skill for deciding who may be offered and may call AI tools in CrestApps.Core 2.0. Covers the IAIToolAccessGate, the access rules AnonymousSafe, RequireSignedInUser, RequirePermission and RequirePolicy, IAIToolAccessPolicy, AIToolPermissionPolicyBase and GetAuthorizedRecord, callers and trust (visitor, user, service), IAIServiceIdentityProvider for background work and API keys, rules stored on tool instances, MCP and A2A connections and agent profiles (AIToolCallerSettings, AIToolCallers), IAIToolPermissionResolver and AIToolPermissionOptions DefaultPolicyName, ToolRegistryEntry AccessSubject, approval floors, IAIToolAccessEvaluator and AIToolPickerSelection for pickers, and the IAIToolAuditSink. Use it when a tool, agent, tool instance or connection never reaches the model, a call is refused, background work or an API-key client gets no tools, permissions must limit an AI tool, tool calls must be audited, or a host upgrades from per-user tool checks.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps.Core Tool Access

One component, `IAIToolAccessGate` (namespace `CrestApps.Core.AI.Tooling`), answers two questions with the same rules on every path (AI sessions, chat interactions, every orchestrator, voice, post-session work, agents, MCP server, WebMCP):

- **May the tool be offered to this caller?** Asked before anything reaches the model. A tool that is not offered leaves no trace: not in the tool list, system prompt, plan, `findToolsForTask`, `tools/list` or WebMCP.
- **May this call run?** Asked with the model's arguments right before the tool runs, outside the approval wrapper, so an earlier approval never stands in for access.

The profile or interaction decides which tools a request *could* use; the gate keeps the ones its caller may use. An approval (`crestapps-core-ag-ui`) is a confirmation, not an access check.

## Guidelines

- Declare exactly one rule on every `AddCoreAITool` registration. **A tool without a rule is never offered and never runs**; there is no default and no switch to turn this off.
- Do not check permissions in tool code. Declare the rule; keep per-record decisions in the domain service or in a policy.
- A `null` principal is a visitor, never trusted server code. Background work that needs more than `AnonymousSafe` tools runs as a service identity.
- Set `AIToolPermissionOptions.DefaultPolicyName` (or your own `IAIToolPermissionResolver`). Until then, nobody can call a tool instance, MCP or A2A connection or agent that stores no rule.
- Assert in a test that `AIToolDefinitionOptions.GetToolsWithoutAccessRule()` is empty.

## Rules for Tools Registered in Code

| Builder method | Offered to | A call runs when |
|---|---|---|
| `.AnonymousSafe()` | Everyone | Always. For public reads or the caller's own session |
| `.RequireSignedInUser()` | A signed-in person | The caller is a signed-in person; visitors and service identities are refused |
| `.RequirePermission(IAuthorizationRequirement)` | Whoever meets the requirement | The same check through `IAuthorizationService`. Visitors and services can meet it where the application grants it, but a visitor never gets a `Destructive` or `Security` tool this way |
| `.RequirePolicy<TPolicy>()` | Whoever the policy's `CanOfferAsync` allows | The `IAIToolAccessPolicy` allows this call |

```csharp
builder.Services
    .AddCoreAITool<SearchHelpTool>("searchHelp")
        .WithDescription("Searches the public help pages.")
        .AsRead()
        .AnonymousSafe()
        .Selectable();

builder.Services
    .AddCoreAITool<ListOrdersTool>("listOrders")
        .WithDescription("Lists orders.")
        .AsRead()
        .RequirePermission(new ManageOrdersRequirement())
        .Selectable();

builder.Services
    .AddCoreAITool<GetInvoiceTool>("getInvoice")
        .WithDescription("Gets one invoice by its number.")
        .AsRead()
        .RequirePolicy<OwnInvoicePolicy>()
        .Selectable();
```

`ManageOrdersRequirement` stands for the application's `IAuthorizationRequirement` with its handler. A second rule on one tool throws, and so does `.AnonymousSafe()` on a `Destructive` or `Security` tool. A host can replace a library tool's rule:

```csharp
builder.Services.PostConfigure<AIToolDefinitionOptions>(options =>
    options.Tools["generate_image"].AccessRule = AIToolAccessRule.ForPermission(new StaffRequirement()));
```

### Policies

Use a policy when the answer depends on the record or the arguments. The record passed to `Allow` reaches the tool, so it is loaded once:

```csharp
using CrestApps.Core.AI.Extensions;
using CrestApps.Core.AI.Tooling;

public sealed class OwnInvoicePolicy : IAIToolAccessPolicy
{
    private readonly IInvoiceStore _store;

    public OwnInvoicePolicy(IInvoiceStore store)
    {
        _store = store;
    }

    public async ValueTask<bool> CanOfferAsync(AIToolOfferContext context, CancellationToken cancellationToken = default)
        => !context.Caller.IsVisitor && await _store.HasAnyAsync(context.User.Identity.Name, cancellationToken);

    public async ValueTask<AIToolAccessDecision> AuthorizeAsync(AIToolAccessContext context, CancellationToken cancellationToken = default)
    {
        context.Arguments.TryGetFirstString("number", out var number);

        var invoice = await _store.FindAsync(number, cancellationToken);

        // The same answer for a missing invoice and someone else's.
        return invoice is not null && invoice.Owner == context.User.Identity.Name
            ? AIToolAccessDecision.Allow(invoice)
            : AIToolAccessDecision.Refuse("The user has no invoice with that number.");
    }
}

// In GetInvoiceTool.InvokeCoreAsync:
var invoice = arguments.GetAuthorizedRecord<Invoice>();
```

- `CanOfferAsync` is optional. By default a policy tool is offered to signed-in people only, not to service identities.
- With a permission behind the policy, derive from `AIToolPermissionPolicyBase` (constructor takes `IAuthorizationService`) and return the permission's `Requirement`: every caller who holds it, services included, is offered the tool, and `AuthorizeAsync` decides each record.
- A policy never runs for a visitor unless it returns `true` from `DecidesForVisitors` (for example to serve phone or SMS customers).
- `context.IsSignedInUser` is a person only; `context.IsAuthenticated` includes service identities. `context.Definition` is `null` for tools not registered in code; read `context.Subject`.

## Callers

`AIToolCaller.FromPrincipal(principal)` gives each caller a `Trust`:

| Trust | Who |
|---|---|
| `Visitor` | Nobody signed in, or no principal |
| `User` | A signed-in person. An app-only (client credentials) token also counts as `User`; a host that accepts them should mark them with `AIServiceIdentity.EnsureServicePrincipal` in its own gate |
| `Service` | Work without a person, run as a service identity |

The caller comes from `IUserAccessor` (namespace `CrestApps.Core.Security`): a principal set with `BeginScope(principal)`, else one assigned to `User` on this async flow (the hubs do this), else `HttpContext.User`. `BeginScope(null)` means a visitor.

### Service Identities

Post-session processing, workflows and API-key clients ask the host who they run as. The default provider answers `null`, so they run as visitors. Register a provider to give them grants:

```csharp
using System.Security.Claims;
using CrestApps.Core.AI.Tooling;

public sealed class MyServiceIdentityProvider : IAIServiceIdentityProvider
{
    public ValueTask<ClaimsPrincipal> GetPrincipalAsync(AIServiceIdentityContext context, CancellationToken cancellationToken = default)
    {
        if (context.Kind != AIServiceIdentityKind.PostSession)
        {
            return ValueTask.FromResult<ClaimsPrincipal>(null);
        }

        return ValueTask.FromResult(AIServiceIdentity.CreatePrincipal("post-session", [new Claim(ClaimTypes.Role, "Analyst")]));
    }
}

builder.Services.AddScoped<IAIServiceIdentityProvider, MyServiceIdentityProvider>();
```

`AIServiceIdentityKind` is `Other`, `PostSession`, `Workflow`, `McpKey` or `A2AKey`. Never name an authentication scheme or token type `AIService`; it is reserved for these principals. Running your own background work this way is in [identities-pickers-and-audit.md](references/identities-pickers-and-audit.md).

An API key lets a client in and grants no tools: MCP and A2A key clients are visitors unless the provider maps `McpKey` or `A2AKey` to an identity.

## Rules for Tools Configured as Data

Records store their rule in `Properties`, always with the fields of `AIToolCallerSettings`:

| Record | Metadata (`record.Put(...)`) | Extra fields |
|---|---|---|
| `AIToolInstance` | `AIToolInstanceAccessMetadata` | `Kind`, `RequiresApproval` |
| `McpConnection` | `McpConnectionAccessMetadata` | `Kind`, `RequiresApproval`, `Tools` (overrides per remote tool name) |
| `A2AConnection` | `A2AConnectionAccessMetadata` | `Kind`, `RequiresApproval` |
| `AIProfile` of type `Agent` | `AIAgentAccessMetadata` | none |
| `McpPrompt`, `McpResource` | `McpCapabilityAccessMetadata` | none |

`Callers` is an `AIToolCallers` value: `Default` (the application's default permission for that kind of record), `Anyone`, `SignedInUsers`, or `Permissions` (any name in `Permissions` is enough).

```csharp
agent.Put(new AIAgentAccessMetadata { Callers = AIToolCallers.SignedInUsers });

instance.Put(new AIToolInstanceAccessMetadata
{
    Callers = AIToolCallers.Permissions,
    Permissions = ["ManageOrders"],
    Kind = AIToolKind.Read,
});
```

- A record saved without metadata reads as `Default`. MCP and A2A connections are then also `External`, so each call needs an approval.
- `Anyone` is refused on save for `Destructive` and `Security` tools and for tool instance sources that do not allow it. `Permissions` without a name is refused too.
- An explicit `RequiresApproval = true` is an **approval floor**: the tool asks before every call, even when the profile's `AIToolApprovalSettings` runs its kind without asking. An approval that comes only from the kind can be lifted by the profile.

Details per record are in `crestapps-core-tool-instances`, `crestapps-core-mcp`, `crestapps-core-a2a` and `crestapps-core-ai-agents`.

### Permission Names and the Default Permission

`IAIToolPermissionResolver` turns names into checks for `IAuthorizationService`. The default resolver reads a name as an ASP.NET Core authorization policy name and the default permission as one policy:

```csharp
using CrestApps.Core.AI.Tooling;

builder.Services.Configure<AIToolPermissionOptions>(options => options.DefaultPolicyName = "Admin");
```

Replace it to map each record to its own permission. Return `null` for an unknown name, which lets nobody in:

```csharp
public sealed class PermissionResolver : IAIToolPermissionResolver
{
    public ValueTask<AIToolPermissionCheck> ResolveAsync(string permissionName, CancellationToken cancellationToken = default)
        => ValueTask.FromResult(new AIToolPermissionCheck(new NamedPermissionRequirement(permissionName)));

    public ValueTask<AIToolPermissionCheck> ResolveDefaultAsync(AIToolAccessResource resource, CancellationToken cancellationToken = default)
        => ValueTask.FromResult(new AIToolPermissionCheck(new NamedPermissionRequirement($"Use{resource.Type}"), resource));
}

builder.Services.AddScoped<IAIToolPermissionResolver, PermissionResolver>();
```

`NamedPermissionRequirement` is the application's own requirement; its handler must deny names it does not know. `resource.Type` is an `AIToolAccessResourceType` (`ToolInstance`, `McpConnection`, `A2AConnection`, `AgentProfile`, `McpPrompt`, `McpResource`).

## Tools From a Custom Provider

Every `ToolRegistryEntry` needs an `AccessSubject`. The registry drops an entry without one and logs a warning:

```csharp
new ToolRegistryEntry
{
    Id = "crm:lookup",
    Name = "lookupCustomer",
    Description = "Finds a customer by e-mail.",
    Source = ToolRegistryEntrySource.Local,
    AccessSubject = AIToolAccessSubject.Create(
        AIToolAccessSubjectType.ToolInstance,
        "lookupCustomer",
        sourceId: "crm",
        AIToolAccessRule.ForPermission(new ViewCustomersRequirement())),
    CreateAsync = _ => ValueTask.FromResult<AITool>(new LookupCustomerFunction()),
}
```

For known sources use `ForDefinition`, `ForToolInstance` (or `AIOptions.CreateToolInstanceSubject(instance)`), `ForMcpTool`, `ForA2AAgent`, `ForAgentProfile`, `ForClientTool` or `ForSessionFunction`. Rules come from `AIToolAccessRule.AnonymousSafe`, `SignedInUser`, `ForPermission`, `ForPolicy<T>()`, `ForPermissionNames` and `ForDefaultPermission`. Code that runs a function itself wraps it with `function.WithAccessCheck(subject)`.

`GetKeyedService<AITool>(name)` and `IAIToolsService.GetByNameAsync(name)` return the tool wrapped in its check. Reach the class with `tool.GetService<MyTool>()`.

## Name a Tool Only When It Is Offered

Custom prompt text that names a tool asks first, or it reveals a tool the caller may not use:

```csharp
if (await serviceProvider.IsAIToolOfferedAsync("searchHelp", cancellationToken))
{
    // Add the instruction that names searchHelp.
}
```

`GetOfferedAIToolNamesAsync(names)` filters a list, and `context.OffersAgentToCallerAsync("my-agent")` on an `OrchestrationContext` answers for an agent.

## Change the Decision

Derive from `DefaultAIToolAccessGate` and register it as `IAIToolAccessGate`. Override:

- `AuthorizePermissionAsync(AIToolCaller, object resource, IEnumerable<IAuthorizationRequirement>, IServiceProvider, CancellationToken)`: every permission check, for rules in code and rules stored as data.
- `OfferPolicyAsync` and `AuthorizePolicyAsync`: policy rules.
- `AuthorizeConfiguredPermissionAsync`: how permission names and the default permission are resolved.

Offers are cached per DI scope by tool, caller and rule; every call is decided again. A check that throws refuses.

## Pickers

`IAIToolAccessEvaluator.IsAuthorizedAsync(user, toolName)` only decides which tools a user may **pick** in profile, template and chat interaction editors. It decides no offer or call, and neither the MCP server nor WebMCP asks it. The default lets a user pick a code tool the gate would offer them. Apply posted selections with `AIToolPickerSelection`, so a user can neither add nor remove what they may not pick (see the [reference](references/identities-pickers-and-audit.md#save-a-picker)).

## Audit

Every call of a `Write`, `Destructive`, `External` or `Security` tool, every refused call, and one record per request of the tools not offered go to `IAIToolAuditSink`. The default `LoggingAIToolAuditSink` logs argument names only. See the [reference](references/identities-pickers-and-audit.md#keep-an-audit-trail) for the record and a custom sink.

## Troubleshooting

- **A tool never reaches the model**: it declares no rule, or the gate does not offer it to this caller. Look for the `NotOffered` audit record, whose reasons are `not_allowed`, `no_rule`, `offer_error` or `connection_access`.
- **Agents, tool instances or connections vanished after an upgrade**: they store no rule and no default permission is mapped. Set `DefaultPolicyName` or `Callers`. A warning is logged once.
- **MCP connection offers no tools although its rule allows the caller**: an administrator has not accepted its tools yet (see `crestapps-core-mcp`).
- **Post-session tasks or workflows lost their tools**: they run as visitors; register an `IAIServiceIdentityProvider`.
- **A service identity is not offered a policy tool**: derive the policy from `AIToolPermissionPolicyBase` or override `CanOfferAsync`.
- **The whole scope seems ignored**: `BeginAIServiceIdentityScope` was called in an `async` helper. Begin it in the method that runs the work.
- **Metrics**: `crestapps.core.ai.tool.denied` has `reason` `access`, `no_rule`, `no_subject` or `approval` for tools left out, and `call_access`, `no_rule` or `access_error` for refused calls.

## Upgrading Within 2.0 Previews

- Add a rule to every tool registration and an `AccessSubject` to every custom registry entry.
- `ToolMaterializationOptions.EnforceListableAccess` and `User` are removed. `AIToolDefinitionOptions.RequireAccessRules`, `ToolMaterializationResult.DeniedToolNames` and `IAIToolCallAuthorizer` are obsolete; move an authorizer's logic into the gate.
- AI sessions are filtered per caller too; a profile no longer opens its tools to everyone who may use it.
- A custom `IAIToolAccessEvaluator` no longer guards run time. Move those checks into rules or the gate.
- `DefaultToolMaterializer`, `DefaultToolRegistry`, `ClaudeOrchestrator`, `CopilotOrchestrator` and `PostSessionProcessingService` have new constructors; hosts that resolve them from the container change nothing.
