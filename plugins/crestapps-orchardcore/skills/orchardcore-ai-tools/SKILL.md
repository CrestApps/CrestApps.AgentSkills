---
name: orchardcore-ai-tools
description: Skill for registering, authorizing and selecting AI tools (functions) in Orchard Core with CrestApps AI Services (CrestApps.OrchardCore.AI). Covers AddCoreAITool and the AIToolBuilder (title, description, category, kinds such as AsRead and AsDestructive, Selectable, Hidden, RequireApproval), the access rule every tool must declare (RequirePermission, RequirePolicy, RequireSignedInUser, AnonymousSafe), AIToolRecordPolicy and GetAuthorizedRecord, AIToolCallerPrincipal, who may call and who may pick a tool, visitors, workflows and MCP clients, running AI work as a role, tools that ask first, the audit trail of tool calls, system versus selectable tools, where selections are stored, the AccessAnyAITool permission, record kinds with AddAIRecordKind, and the tool catalogs. Use this skill when requests mention Orchard Core AI tools, custom AI functions, a tool that is refused or does not run, tool permissions, or tools missing for a role.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core AI Tools

A tool is a named `AITool` (usually an `AIFunction`) registered in code. Profiles, templates, chat interactions, and workflow tasks select tools by name; the orchestrator resolves them as keyed services for each request, after an authorization check.

## Guidelines

- Enable `CrestApps.OrchardCore.AI` for the tool pickers, permissions, and access evaluator. Install CrestApps packages in the web/startup project.
- Register a tool with `services.AddCoreAITool<TTool>(name)`; it adds the definition to `AIToolDefinitionOptions` and a keyed `AITool` singleton under the same name. Names must be unique and stable.
- **Every tool must declare who may call it**, with exactly one of `RequirePermission(permission)`, `RequirePolicy<TPolicy>()`, `RequireSignedInUser()` or `AnonymousSafe()`. A tool without a rule is refused on every call, and the log names it. The rule is checked right before each call, whichever profile, agent, MCP client or phone call makes it.
- Don't check permissions inside the tool. The registration decides; the tool only does its work.
- Declare the tool's kind (`AsRead()`, `AsWrite()`, `AsDestructive()`, `AsExternal()`, `AsSecurity()`). The last three ask the user for approval. A write that visitors see at once, such as publishing, should ask too: `services.Configure<AIToolApprovalOptions>(options => options.AskFirst(MyTool.TheName))`.
- Register a module's tools in a startup with `[RequireFeatures(AIFeatureIds.Agent)]`, as every CrestApps module does, so they show only while the Orchard Core AI Agent feature is on.
- **A new tool is a system tool by default.** System tools are auto-included by the orchestrator, never appear in pickers, and are never exposed by the MCP server. Call `.Selectable()` to show it in pickers, or `.Hidden()` to keep it out of pickers while letting a profile (for example a system agent) reference it by name.
- Only selectable tools can be opted in for MCP clients (`orchardcore-ai-mcp-server`).
- Descriptions are what the model reads to choose a tool. Describe side effects and required arguments precisely.
- Do not make destructive or privileged tools selectable for ordinary users.

## Register a custom tool

```csharp
using System.Text.Json;
using CrestApps.Core.AI;
using CrestApps.OrchardCore;
using CrestApps.OrchardCore.AI.Access;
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
            .WithTitle(S["Order lookup"])
            .WithDescription(S["Looks up a customer's order status by order number."])
            .WithCategory(S["Commerce"])
            .AsRead()
            .RequirePermission(OrdersPermissions.ManageOrders)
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

    protected override ValueTask<object> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        if (!arguments.TryGetValue("orderNumber", out var value) || value is null)
        {
            return ValueTask.FromResult<object>("The orderNumber argument is required.");
        }

        // Resolve scoped services from arguments.Services. The access rule already ran: don't check permissions here.
        return ValueTask.FromResult<object>($"Order {value} is in transit.");
    }
}
```

The tool is a singleton. Resolve tenant services per call from `arguments.Services`, never through constructor-injected scoped services.

### Builder methods

| Method | Effect |
|---|---|
| `WithTitle`, `WithDescription`, `WithCategory` | Picker text and grouping (title and description default to the name) |
| `RequirePermission`, `RequirePolicy<T>`, `RequireSignedInUser`, `AnonymousSafe` | Who may call the tool. Declare exactly one; a second one throws |
| `AsRead()`, `AsWrite()` | The tool only reads, or makes a change that can be undone |
| `AsDestructive()`, `AsExternal()`, `AsSecurity()` | Deletes, sends or pays, or changes access: asks for approval. A profile's tool approval setting (`AIToolApprovalSettings`) can let these run without asking; only a user with **Access any AI tool** may turn that on |
| `WithPurpose` | Purpose tag the orchestrator can use to discover tools (see `AIToolPurposes`) |
| `WithDependency`, `WithDependencies` | Tools automatically included when this tool is selected |
| `WithoutDependency`, `WithoutDependencies` | Remove a dependency |
| `Selectable()` | Not a system tool, shown in pickers |
| `Hidden()` | Not a system tool, not shown in pickers, still selectable by name |
| `RequireApproval()` | The chat UI and admin widget ask the user to **Allow** or **Deny** each call before it runs (AG-UI interrupt); always asks, whatever the kind. Where nobody can click **Allow** (a workflow, a voice call, an MCP client), a tool that asks does not run. See `orchardcore-ai-chat` |

`AIToolDefinitionOptions.GetSelectableTools()` returns the tools that are neither system nor hidden.

## How the tool set is built

For every completion, the orchestrator asks its registry providers for tools:

1. `ProfileToolRegistryProvider` returns the tool names configured on the completion context, skipping system tools.
2. `SystemToolRegistryProvider` adds the system tools.
3. Tool instances (`orchardcore-ai-tool-instances`), agents (`orchardcore-ai-agent`), MCP connections, and A2A connections contribute their own entries.
4. Each selected tool's dependencies are added.
5. The tools are materialized and added to the request.

Three checks apply:

| Check | When | How |
|---|---|---|
| **May the caller be offered the tool?** | When the tools of a turn are read, in every chat, agent, phone call, workflow, MCP client and browser agent | The access gate (`IAIToolAccessGate`, `OrchardCoreAIToolAccessGate`): a tool the caller may not call never reaches the model |
| **May the person pick the tool?** | In the tools editors of profiles, templates, chat interactions and the MCP server and WebMCP settings, and again when a **chat interaction** message is sent | `IAIToolAccessEvaluator` (`OrchardCoreAIToolAccessEvaluator`). A tool the person may not pick is removed from the interaction's request, not failed, and a `Warning` log entry lists it |
| **May the caller call the tool?** | Right before every call, in a chat, an agent, a phone call, an MCP client or a browser agent | The same gate, with the tool's own access rule and the call's arguments. No rule means refused |

The gate also decides for tool instances, remote MCP tools, remote A2A agents and agent profiles, whose rule is set on a **Who may use it** card (see below). On top of the rules, it:

- never offers a **Security** tool to work without a person: a role chosen for unattended work, an API key, or an OpenID application without a user;
- never offers a **Destructive** tool to a visitor, or to a key or service that acts as one, whatever the Anonymous role holds;
- reads the signed-in user's account again at each turn and before each call. When the account was disabled, a role was taken away or the password changed since they signed in, no tool runs until they sign in again.

Never rely on a profile alone to protect a tool. See `crestapps-core-tool-access` for the framework side.

A hidden tool reaches a session only when the session names it: through a profile or agent selection, a
dependency, or the completion context's `AICompletionContext.ToolNames` (plus `OrchestrationContext.MustIncludeTools`
to keep the selection from dropping it). The call and hand-off tools of automated conversations (**End the
call**, **Press keys**, **Collect digits securely**, **Transfer to live agent**) are registered hidden for this
reason: as system tools they reached every chat on the site. Register channel-only tools the same way.

## Who may call a tool

| Rule | Who may call it |
|---|---|
| `.RequirePermission(permission)` | People who hold the Orchard Core permission: use the one of the admin action the tool does |
| `.RequirePolicy<TPolicy>()` | A signed-in caller the policy allows, when the answer depends on the record |
| `.RequireSignedInUser()` | A signed-in user, for a tool that works only on their own data. An API key, an application or work that runs as a role is not a user |
| `.AnonymousSafe()` | Anyone, for public data or the caller's own session (such as their cart) |

A policy that checks the permission on one record derives from `AIToolRecordPolicy<TRecord>` (`CrestApps.OrchardCore.AI.Access`, in `CrestApps.OrchardCore.Abstractions`). It loads the record once and hands it to the tool, which reads it with `arguments.GetAuthorizedRecord<TRecord>()`:

```csharp
public sealed class EditInvoicePolicy : AIToolRecordPolicy<Invoice>
{
    private readonly IInvoiceManager _invoices;

    public EditInvoicePolicy(IAuthorizationService authorizationService, IInvoiceManager invoices)
        : base(authorizationService)
    {
        _invoices = invoices;
    }

    public override Permission Permission => InvoicingPermissions.ManageInvoices;

    protected override async ValueTask<Invoice> FindAsync(AIToolAccessContext context, CancellationToken cancellationToken)
        => context.Arguments.TryGetFirstString("number", out var number)
            ? await _invoices.FindByNumberAsync(number, cancellationToken)
            : null;

    // The same answer for a missing record and one the caller may not use.
    protected override string GetRefusal(AIToolAccessContext context)
        => "The user has no invoice with that number.";
}

// Registration:
services.AddCoreAITool<UpdateInvoiceTool>(UpdateInvoiceTool.TheName)
    .AsWrite()
    .RequirePolicy<EditInvoicePolicy>()
    .Selectable();
```

- Override `CanRunWithoutRecordAsync` for a tool that also works when the call names no record. The default is no.
- Derive from `AIToolPermissionPolicy` (`Permission`, `AuthorizeAsync`) when the tool needs a permission and its own check, and from `AllPermissionsPolicy` (`Permission`, `OtherPermissions`) when the caller needs several permissions.
- A tool that lists records needs a permission that covers every record it can return.
- `AIToolCallerPrincipal.Get(arguments.Services)` returns the caller, and `GetSignedIn` returns `null` for a visitor. Use them to act in the caller's name, not to authorize.

| Caller | Can call |
|---|---|
| A signed-in user | Tools whose permission their roles hold |
| A visitor, and the customer on a phone call or in a text conversation | `AnonymousSafe` tools, and tools whose permission the Anonymous role holds (such as NLWeb's `ask`) |
| A workflow's AI task or a post-session task | What a visitor may call, or what the role chosen for it allows |
| A server API key of the AI API (`cak_`) | What its roles allow. A browser key (`cpk_`), or a key without a usable role, is a visitor |
| An MCP client with OpenID Connect | What the roles of its user or application allow |
| An MCP or A2A client with the server's settings key | What a visitor may call, or what the role of **The settings key acts as** allows |
| An MCP or A2A client without authentication | What a visitor may call |

Never grant a manage permission to Anonymous or Authenticated to make a tool work: it opens the admin pages and APIs behind it too.

### Tools configured as data

Tool instances, MCP connections, A2A connections, agent profiles, and the prompts and resources of the MCP server have no registration, so their editors have a **Who may use it** card: **Who may call it** (holders of the record's own permission, anyone, signed-in users, or holders of specific permissions), **What it does** (the kind) and **Requires approval** (always on for External, Destructive and Security).

| Record | Rule in `Properties` | Own permission (the default) | Implied by |
|---|---|---|---|
| Tool instance | `AIToolInstanceAccessMetadata` | `AccessAITool_{functionName}` | **Access any AI tool** |
| Agent profile | `AIAgentAccessMetadata` | `AccessAIAgent_{name}` | **Access any AI agent** |
| MCP connection | `McpConnectionAccessMetadata`, with `Tools` for single tools | `AccessMcpConnection_{id}` | **Access the tools of any MCP connection** |
| A2A connection | `A2AConnectionAccessMetadata` | `AccessA2AConnection_{id}` | **Access the agents of any A2A connection** |
| MCP prompt, MCP resource | `McpCapabilityAccessMetadata` | `AccessMcpPrompt_{id}`, `AccessMcpResource_{id}` | **Access any MCP server prompt**, **Access any MCP server resource** |

```json
"Properties": {
  "AIToolInstanceAccessMetadata": {
    "Callers": "Permissions",
    "Permissions": [ "ViewOrders" ],
    "Kind": "Read",
    "RequiresApproval": false
  }
}
```

- `Callers` is `Default`, `Anyone`, `SignedInUsers` or `Permissions`; `Kind` is `Read`, `Write`, `External`, `Destructive` or `Security`.
- The own permission is only the fallback: the **Roles** page lists it while the rule is `Default`, or `Permissions` that names none.
- In the editors a user picks only permissions they hold, and opening a record to more callers, lowering its kind or turning its approval off needs the matching "any" permission. A permission the Anonymous role holds counts as anyone.
- `Anyone` is refused for a record that deletes data or changes security settings.
- A recipe is checked against the source's limits only, not against the rights of the person who runs it. Review recipes from others.

### Run AI work as a role

Work without a person runs as **Visitor** (what the Anonymous role may do) unless a setting names a role:

| Work | Setting | Recipe |
|---|---|---|
| Post-session tasks, **Analyze again** and the conversation simulator | **Run post-session tasks as**, on the **Post-session processing** card of the profile or template | `AIServiceIdentitySettings.RoleName` in the profile's `Settings` |
| Both AI completion workflow tasks | **Run AI tools as** on the task | `RunToolsAsRoleName` in the activity's `Properties` |
| Clients with the MCP server's settings key | **The settings key acts as** on the **Authentication** card | `McpServerSettings.KeyRoleName` |
| Clients with the A2A host's settings key | **The settings key acts as** on the **A2A host** card | `A2AHostSettings.KeyRoleName` |

- The work holds exactly that role's permissions plus the Anonymous role's, never the Authenticated role's. Create a role with only what the work needs, such as **Send notifications to users with AI tools**.
- It is a service, not a person: tools with `RequireSignedInUser()` and Security tools refuse it. A write tool that only asks first (`AskFirst`) runs without asking, as its role allows.
- Only a signed-in user who holds every permission of a role may pick it. Administrator, and roles that hold a security-critical permission or one that runs the site (tenants, features, settings, OpenID, secrets, remote deployment, AI API keys), can never be used. A recipe that names such a role, or one that doesn't exist, is ignored with a warning in the log.
- While work runs as a role someone can't pick, that person can't change the work either: the tasks, the prompt, and the profile, agents, deployments, connections and tool instances it uses.
- A module with a permission over all records and one per record adds the pair to `AIServiceIdentityOptions.RecordPermissions`.
- Every run with a role is logged with the profile or workflow and the role.

## Where selections are stored

| Surface | Editor | Storage |
|---|---|---|
| AI Profile | **Capabilities** tab, **Tools** | `FunctionInvocationMetadata.Names` (the legacy `AIProfileFunctionInvocationMetadata` is read and removed on save) |
| AI Profile Template (Profile source) | **Capabilities** tab | `ProfileTemplateMetadata.ToolNames` |
| Chat Interaction | **Capabilities** tab | `ChatInteraction.ToolNames` |
| AI Completion using Direct Config task | **Capabilities** tab | `ToolNames` of the task's embedded `ChatInteraction` |
| Post-session processing | **Data processing and metrics** tab, **Post-session processing** card | Stored apart from the live selection |

Pickers list only the selectable tools the editing user may pick, grouped by category, and saving changes only those. A tool someone with more access ticked stays, shown greyed out. A saved tool whose feature is off is shown as **Unavailable** and works again once the feature is back; only a user with **Access any AI tool** can untick it. A deleted tool instance is dropped on save.

Each checkbox posts its tool's name as `SelectedToolNames` (`SelectedPostSessionToolNames` for post-session tools), so only ticked tools are posted. A view that overrides `EditProfileTools_Edit`, `ChatInteractionTools_Edit` or `AIProfilePostSession_Edit` should post the names the same way: posting two values for every tool passes ASP.NET Core's limit of 1,024 form values on a site with many modules, and the save fails with a 400.

## Permissions

| Permission | Meaning |
|---|---|
| `AccessAnyAITool` | Pick every tool. Security critical; granted to Administrator by default. It does not let anyone call a tool whose own rule refuses them. |
| The permission in the tool's rule | Pick and call the tool. An `AnonymousSafe` tool can be picked by anyone. |
| `AccessAITool_{toolName}` | Pick, and call, one tool instance while its rule falls back to its own permission. Also exists for a tool without a rule, which is still refused when called. |

A role that was given **Access AI tool** for a tool that now declares its rule needs that tool's permission instead; nothing is granted on upgrade. Which profile a person may reach is decided by `QueryAnyAIProfile` or `QueryAIProfile_{profileName}`.

### How the caller is resolved

The caller of the pick check comes from the framework's `IUserAccessor`, not `IHttpContextAccessor`. The AI chat hubs publish the connection principal for each invocation, so checks over SignalR match checks over HTTP.

- **No caller** (background task, workflow, recipe): the pick check is skipped, and the gate offers what a visitor, or the role chosen for the work, may call.
- **Anonymous caller** of a checked request: the check runs, so only what the `Anonymous` role is granted applies.

## Audit trail of tool calls

With `OrchardCore.AuditTrail` on, the **AI tools** category records calls of tools that change data, delete, reach outside the site or change security settings (**AI tool called**, **AI tool call failed**), every refused call (**AI tool call refused**), and **AI tool access changed**: who may use a tool, a connection, an agent or a key, before and after. **AI tools not offered** is off by default. Without the feature, the records go to the site's log only.

Events hold argument names, and secrets are always redacted. To keep the redacted values too, set `OrchardCore:CrestApps:AI:ToolAudit:LogArgumentValues` to `true`.

## Built-in tool catalogs

The tools and agents of every CrestApps module register only while `CrestApps.OrchardCore.AI.Agent` and the module's own feature are on. The [tool catalog](https://orchardcore.crestapps.com/docs/ai/tools) describes them all, [tool names by feature](references/tool-catalog.md) lists their names, and `docs/engineering/ai/tool-access-rules.md` in CrestApps.OrchardCore names the rule of each.

| Feature | Tools |
|---|---|
| `CrestApps.OrchardCore.AI.Agent` | Tools for almost everything an admin can do in Orchard Core and the AI modules, such as content, media, menus, users, roles, settings, workflows, AI profile, AI conversation (`listAIConversations`, `viewAIConversation`, `getAIContactMemory`), AI quality (`summarizeAIQuality`, `listAITestCases`, `runAITests`, `listAIAlerts`, with AI Quality) and analytics tools. See `orchardcore-ai-agent`. |
| `CrestApps.OrchardCore.NLWeb` | `ask`: asks the site a question and returns matching content items as schema.org objects. Runs as the caller with `QueryNLWeb` and returns only published items the caller may view |
| `CrestApps.OrchardCore.Seo` | `getSchemaOrgOptions`, `configureContentTypeSchemaOrg`, `configureSiteStructuredData`, `getContentItemStructuredData` and the SEO Expert tools. See `orchardcore-advanced-seo` |
| `CrestApps.OrchardCore.AI.WebMcp` | Tools a browser page registers on `document.modelContext`, run through the AI chat for profiles with **Allow page tools**. See [orchardcore-ai-webmcp](../orchardcore-ai-webmcp/SKILL.md) |
| `CrestApps.OrchardCore.AI.Memory` | Search, list, save, and remove user memories (authenticated users with memory enabled). See `orchardcore-ai-memory`. |
| `CrestApps.OrchardCore.AI.A2A` | `listAvailableAgents`, `findAgentForTask`, `findToolsForTask`. See `orchardcore-ai-a2a-client`. |
| AI Documents features | Document, tabular, PowerPoint, Word, and PDF tools and system agents. See `orchardcore-ai-documents`. |
| `CrestApps.OrchardCore.Tickets` | `listTicketOptions`, `searchTickets`, `getTicket`, `createTicket`, `addTicketReply`, `updateTicket` (category **Tickets**; act for the signed-in person within their ticket permissions). See `orchardcore-tickets`. |
| `CrestApps.OrchardCore.AgenticCommerce` (with Products Listing and Product Feeds) | `searchStoreProducts`, `getStoreProduct`, `addToStoreCart`, `getStoreCart`, `startStoreCheckout` (category **Commerce**; marked safe for anyone, never pays). See `orchardcore-agentic-commerce`. |
| `CrestApps.OrchardCore.Learning.AI` (Learning Assistant) | `getMyLearningProgress`, `getMyNextLesson`, `explainMyQuizResult` (with Learning Assessments), `listOverdueLearners`, `listLearnersExpiringSoon`. See `orchardcore-learning`. |

Functions an administrator creates from a tool instance source are tenant data, not code registrations; see `orchardcore-ai-tool-instances`. The **Workflow** source turns a workflow that starts with **AI Tool Called** into a tool (see `orchardcore-ai-conversations`).

## Record kinds instead of new tools

The generic tools `listRecords`, `getRecord`, `saveRecord` and `deleteRecord` work on every record kind a module registers, so a setup catalog needs no tools of its own. The contract is in `CrestApps.OrchardCore.Abstractions` (namespace `CrestApps.OrchardCore.AI.Records`); the record must be a `CatalogItem`.

```csharp
services.AddAIRecordKind<TaxType>("taxType", kind => kind
    .WithTitle(S["Tax type"])
    .WithDescription(S["a kind of tax (sales tax, VAT, excise...) that tax rules name"])
    .WithPermission(TaxationPermissions.ManageTaxation)
    .UseCatalogManager<INamedCatalogManager<TaxType>>()
    .WithProjection(type => new { id = type.ItemId, name = type.Name, description = type.Description })
    .UseEditorReplay());
```

- `WithDescription`, `WithPermission` and `WithProjection` are required. The projection is an allow-list: never return the record itself, its `Properties` or a secret.
- The permission is the kind's access rule: `WithReadPermission` sets a different one for reading.

| Member | What it does |
|---|---|
| `UseEditorReplay(groupId)` | Saves through the record's display drivers (the default); give the editor group when the page uses one |
| `ReadOnly(saveWith, deleteWith)` | The generic tools only list and read the record; refusals name the dedicated tools you pass. Use it when the page binds its own view model or posts a list of objects |
| `WithSecretFields(...)` | Editor fields that hold a secret, besides those named like one (password, secret, token, API key, connection string, private key) |
| `WithInUseCheck(...)` | Returns why a record can't be deleted, or `null` |
| `UseCatalogManager<TManager>()` | Another `ICatalogManager<T>`, such as `INamedCatalogManager<T>`, when the admin pages use it |
| `FindUsing`, `NewUsing`, `ListUsing`, `ValidateUsing`, `SaveUsing`, `DeleteUsing`, `CopyUsing` | Replace one default operation; `ListUsing` gets an `AIRecordQuery` |

- The kind's name is camelCase. A missing description, permission or projection throws at startup.
- Mark an editor view-model property `[SensitiveValue]` (`CrestApps.OrchardCore`) when its name doesn't give away that it is sensitive, such as bank transfer instructions: `saveRecord` and `updateSiteSettings` then only say whether it is set.
- `AIRecordKindOptions.Kinds` holds the registered kinds; `kind.Accept(visitor)` with an `IAIRecordKindVisitor<TResult>` gives the typed `AIRecordKind<T>`.

The kinds the modules register are in [record kinds](references/record-kinds.md).

## Tools that move money

- **Preview, then act.** The preview tool issues a token that works once, and the acting tool runs only with it (`previewRefund`, then `refundOrder`). Use `AIActionPreviewTokens` (`CrestApps.OrchardCore.AI.Core`): `IssueAsync` returns the token and its end (10 minutes), and `TakeAsync` returns `AIActionPreviewTokenResult.Taken`, `Unknown`, `Expired`, `Mismatch` or `Busy`. The scope names the tenant and caller, and the fingerprint names the record, amount and currency, written the same way by both tools.
- **No account numbers.** Run free text (reference, note, reason) through `AIMoneyArguments.RefuseAccountNumbers` (see `crestapps-core-prompt-security`).
- Register the acting tool `.AsExternal()` so each call asks for approval.

## Troubleshooting

| Symptom | Check |
|---|---|
| A registered tool is not in the picker | It is a system tool. Add `.Selectable()`. |
| Every call of a custom tool is refused | It declares no access rule. Add one to its registration; the log names the tool. |
| A tool works for admins but not for a role | Grant the permission of the tool's rule. In a chat interaction, look for the `Warning` that lists excluded tools and the permissions to grant. |
| A tool never runs from a workflow, a post-session task, a call or an MCP client | That work is a visitor unless a role is chosen for it (**Run AI tools as**, **Run post-session tasks as**, **The settings key acts as**), or the tool asks for approval and nobody can answer. |
| A tool instance, connection or agent works for admins only | Its **Who may use it** card is still on its own permission. Grant that permission or change the rule. |
| The chat asks the user to sign in again | Their account, roles or password changed since they signed in. |
| All tools of a module are missing | Enable `CrestApps.OrchardCore.AI.Agent`. |
| An editor cannot see a tool in the picker | The editing user lacks the permission of the tool's rule (or the **Who may use it** rule of a tool instance doesn't let them in). |
| A tool is missing for MCP clients | Only selectable tools can be exposed, and they must be opted in on the **Exposed tools** card. A tool that asks for approval is never exposed. |
| A channel-only tool shows up in every chat | It is registered as a system tool. Register it `.Hidden()` and name it in `AICompletionContext.ToolNames` where it applies. |
| Saving a profile with many tools fails with a 400 | A view that overrides a picker posts every tool. Post `SelectedToolNames`. |
| A tool resolves stale tenant data | Do not inject scoped services into the singleton tool; resolve them from `arguments.Services`. |
