---
name: orchardcore-ai-agent
description: Skill for the CrestApps Orchard Core AI Agent module (CrestApps.OrchardCore.AI.Agent), which turns on the AI tools and agents of every module. Covers the catalog of about 700 tools for Orchard Core (content, media, users, settings, tenants, recipes, workflows) and CrestApps modules (AI, reports, commerce, CRM, contact center, workforce) with the feature each needs, the 59 code-defined agents (AddAIAgent), agent profiles with AgentMetadata Availability and AllowToolInvocation, the Access AI agent permissions and the Anonymous role for visitors, voice and SMS, tools that check the caller's permission or ask for approval, the 3.0 upgrade that turns AI Agent on, and agents versus tools. Use this skill when requests mention AI Agent tools, natural-language site management, agent profiles, AccessAnyAIAgent, Let this agent use its tools, AI tools missing after an upgrade, searchForContentItems, createOrUpdateContentItem, listContentItems, updateSiteSettings, importOrchardCoreRecipe, refundOrder or content-agent.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core AI Agent

The **Orchard Core AI Agent** feature turns on the AI tools and agents of every module, so an assistant can do in natural language what the admin can do: content, media, users and roles, settings, tenants, recipes, workflows, AI configuration, reports, commerce, CRM, contact center and workforce. Agent **profiles** (profiles of type Agent) come from the base AI module and can use these tools; features also bring 59 ready-made agents defined in code.

## Guidelines

- Feature ID `CrestApps.OrchardCore.AI.Agent`; it depends on `CrestApps.OrchardCore.AI` and `CrestApps.OrchardCore.Recipes`. Install `CrestApps.OrchardCore.AI.Agent` in the web/startup project.
- A module's tools and agents register only while **Orchard Core AI Agent** and the module's own feature are both on. [references/tool-catalog.md](references/tool-catalog.md) lists every tool with its feature, permission and whether it asks for approval.
- Almost every tool is **selectable**: it appears grouped by category in the **Tools** section of the **Capabilities** tab, and nothing runs until a profile, template, or interaction selects it.
- `getContentItemSchema` is a **system** tool (auto-included, never in pickers). `createOrUpdateContentItem` depends on it and `importOrchardCoreRecipe` depends on `getOrchardCoreRecipeJsonSchema`, so selecting the main tool brings in its schema tool.
- Tools that change the site act as the signed-in person: they check the permission the matching admin page checks and refuse a caller who is not signed in. The older lookups (`getContentItemById`, `searchForContentItems`) and `sendEmail`, `sendSmsMessage` and `sendNotification` check nothing, so attach them only to profiles whose query permission is restricted.
- Registering tools, agents or record kinds from your own module is covered in `orchardcore-ai-tools`.

## Enable

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.AI",
        "CrestApps.OrchardCore.AI.Agent",
        "OrchardCore.Contents",
        "OrchardCore.ContentTypes",
        "OrchardCore.Features",
        "OrchardCore.Recipes.Core",
        "OrchardCore.Users",
        "OrchardCore.Roles",
        "OrchardCore.Workflows"
      ],
      "disable": []
    }
  ]
}
```

Every other feature in the catalog adds its own tools and agents as soon as it is on.

## Upgrading to 3.0

| Change | What to do |
|---|---|
| Every module's AI tools and agents need **Orchard Core AI Agent** plus the module's feature (before, the AI feature was enough). | Turn on Orchard Core AI Agent. The first start after the upgrade does it once per tenant (`AIAgentUpgradeMigrations`, plus a Chat Interactions counterpart) when a saved AI profile (tools or post-session tools), a chat interaction, or the MCP Server or WebMCP tool list names a tool that needed only AI before: the storefront tools, NLWeb's `ask`, and the Calendars, Dispatch, Invoicing, Learning AI, Payroll AI, Scheduling, SEO, Staff, Surveys AI, Tickets, Workforce and Workforce contact center tools. A site that only uses **Expose all tools** or names those tools in an AI workflow task must turn it on by hand. |
| Using an agent needs **Access AI agent - *agent name*** or **Access any AI agent**. | Grant them under **Access Control > Roles** to every role that used agents, and to **Anonymous** for public widgets, voice calls and SMS. |
| The **Orchard Core AI Agent** tools that delete, disable, import or send ask for approval, and a tool that asks does not run where nobody can click **Allow**. | Run them from the admin chat or chat widget; in workflows, voice, SMS and MCP clients they now return a "not run" result instead of running without asking. |
| Tools that change the site check the caller's permission; the import tools check **Import Data**. | A background task, or a workflow or recipe outside a signed-in person's request, has no caller, so those tools refuse there. |
| Agents run their own tools only when **Let this agent use its tools** is on. | Tick it on existing agents that should act; they run without tools until then. |
| Ticking an agent on the **Capabilities** tab hides the tools it already has from the **Tools** list (with a count). | Nothing; they are unticked because the agent brings them. Unticking the agent shows them again. |

Module-author changes (`AIFeatureIds`, `SelectedToolNames` pickers, preview tokens, record kinds) are in `orchardcore-ai-tools`.

## Tool catalog

The full list is [references/tool-catalog.md](references/tool-catalog.md). The core Orchard groups:

| Group | Requires | Examples |
|---|---|---|
| Content | `OrchardCore.Contents` | `listContentItems`, `getContentItem`, `createOrUpdateContentItem`, `publishContentItem`, `restoreContentItemVersion`, **`deleteContentItem`** |
| Content definitions | `OrchardCore.ContentTypes` | `listContentTypesDefinitions`, `saveContentTypePart`, `saveContentPartField`, `listShapeAlternates` |
| Site structure | `OrchardCore.Menu`, `OrchardCore.Taxonomies`, `OrchardCore.Flows`, `OrchardCore.Autoroute` | `saveMenuItem`, `saveTaxonomyTerm`, `saveNestedContentItem`, **`setHomepage`** |
| Media and search | `OrchardCore.Media`, `OrchardCore.Indexing`, `OrchardCore.Queries` | `listMediaFiles`, **`importMediaFromUrl`**, `saveIndexProfile`, `runQuery` |
| Users and security | `OrchardCore.Users`, `OrchardCore.Roles` | `listUsers`, **`saveUser`**, **`setUserRoles`**, `explainUserAccess`, **`saveRole`** |
| Settings and features | `OrchardCore.Settings`, `OrchardCore.Features`, `OrchardCore.Admin` | `getSiteSettings`, **`updateSiteSettings`**, `enableSiteFeature`, `findAdminPage` |
| Tenants, recipes, deployment | `OrchardCore.Tenants`, `OrchardCore.Recipes.Core`, `OrchardCore.Deployment` | `createTenant`, **`importOrchardCoreRecipe`**, **`saveDeploymentPlan`** |
| Workflows | `OrchardCore.Workflows` | `listWorkflowTypes`, `editWorkflowDraft`, **`runWorkflowType`**, `listWorkflowActivities` |
| AI configuration | `CrestApps.OrchardCore.AI` and its features | `saveAIProfile`, `diagnoseAIProfile`, **`testAIProfile`**, `listAIConversations`, `summarizeAIQuality` |

**Bold** tools ask for approval. `listWorkflowActivities` takes no parameters and returns every workflow activity with its name, display text, category and whether it is an event or a task.

### Schema-driven writes

- Call `getOrchardCoreRecipeJsonSchema` before `importOrchardCoreRecipe`. It returns the root `{ "steps": [...] }` schema and can expand one step while still listing every valid step name. Recipe steps contributed by enabled features (including CrestApps steps such as `Customers` or `IndexUsers`) are listed by these tools and by the MCP recipe-step resource.
- Call `getContentItemSchema` for the parent and nested content types before `createOrUpdateContentItem`, and send nested items (`BagPart`, `FlowPart`, widgets) inside the parent payload. With `CrestApps.OrchardCore.Recipes` enabled the payload is validated against the content type's recipe schema and corrective guidance is returned when it does not match.
- To change one widget or term without resending the whole item, use `saveNestedContentItem`, `saveMenuItem` or `saveTaxonomyTerm`; `getContentItem` with `include: ["nested"]` returns the nested IDs.
- `updateSiteSettings` and `saveRecord` replay the admin editor through its display drivers, so validation and side effects match a save from the page; secrets are never returned or accepted.

## Agent profiles

An AI profile with **Profile type** `Agent` is a reusable specialist that other AI experiences can call.

| Field | Stored in | Meaning |
|---|---|---|
| **Description** | `AIProfile.Description` | What the agent does; used by orchestrators, A2A cards, and MCP tool descriptions |
| **Availability** | `AgentMetadata.Availability` | `OnDemand` (selectable per profile) or `AlwaysAvailable` (offered to every profile) |
| **Let this agent use its tools** | `AgentMetadata.AllowToolInvocation` | Off: the agent runs as a single completion with no tools, whatever is ticked on its **Capabilities** tab (CrestApps.Core `AgentProxyTool`). On: it runs its ticked tools |

Select on-demand agents in the **Agents** section of another profile's or template's **Capabilities** tab; the selection is stored in `AgentInvocationMetadata.Names`. Always-available agents are not listed there because they are always offered.

```json
{
  "steps": [
    {
      "name": "AIProfile",
      "profiles": [
        {
          "Name": "content-editor-agent",
          "DisplayText": "Content Editor Agent",
          "Description": "Finds, drafts, and publishes site content on request.",
          "Type": "Agent",
          "ChatDeploymentName": "default-chat",
          "Properties": {
            "AIProfileMetadata": {
              "SystemMessage": "You manage site content. Confirm before deleting anything."
            },
            "AgentMetadata": {
              "Availability": "OnDemand",
              "AllowToolInvocation": true
            },
            "FunctionInvocationMetadata": {
              "Names": [ "searchForContentItems", "createOrUpdateContentItem", "publishContentItem" ]
            }
          }
        }
      ]
    }
  ]
}
```

An agent called by another agent never delegates further, so delegation is one level deep.

### Agents that come with features

Features define 59 **On demand** agents in code, each with its own instructions and at most 20 tools. They are listed unticked under **Agents** on the **Capabilities** tab of every profile, profile template and chat interaction while **Orchard Core AI Agent** and their feature are on. An agent only carries the tools whose features are on, and its instructions and tools cannot be edited in the admin.

| Area | Agents (technical names) |
|---|---|
| Orchard Core | `content-agent`, `content-type-agent`, `site-structure-agent`, `media-agent`, `seo-agent`, `search-agent`, `user-access-agent`, `security-agent`, `site-configuration-agent`, `tenant-agent`, `deployment-agent`, `workflow-agent`, `admin-design-agent` |
| AI | `ai-profiles-agent`, `ai-models-agent`, `ai-integrations-agent`, `ai-operations-agent`, `ai-knowledge-agent` |
| Commerce | `catalog-agent`, `inventory-agent`, `orders-agent`, `fulfillment-agent`, `payments-agent`, `transactions-agent`, `invoicing-agent`, `subscriptions-agent`, `bookings-agent`, `marketing-agent`, `shop-agent` |
| CRM and contact center | `crm-agent`, `omnichannel-setup-agent`, `customer-service-agent`, `contact-center-setup-agent`, `contact-center-supervisor-agent`, `contact-center-workspace-agent`, `visitor-help-agent` |
| Operations and workforce | `calendar-agent`, `calendar-setup-agent`, `work-orders-agent`, `dispatch-agent`, `field-service-setup-agent`, `workforce-scheduling-agent`, `workforce-requests-agent`, `time-and-attendance-agent`, `workforce-planning-agent`, `my-work-agent` |
| People, data and platform | `tenant-hierarchy-agent`, `parent-tenants-agent`, `staff-agent`, `skills-agent`, `customer-agent`, `account-agent`, `reports-agent`, `report-builder-agent`, `data-connectors-agent`, `webhooks-agent`, `learning-tutor-agent`, `surveys-agent`, `admin-inbox-agent` |

`visitor-help-agent` and `shop-agent` are the ones meant for the **Anonymous** role. A module adds its own agent the same way, with `services.AddAIAgent(...)` from CrestApps.Core in a startup that requires `AIFeatureIds.Agent`:

```csharp
using CrestApps.Core.AI.Agents;
using CrestApps.OrchardCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using OrchardCore.Modules;

namespace MyModule;

[RequireFeatures(AIFeatureIds.Agent)]
public sealed class AIAgentStartup : StartupBase
{
    public const string AgentName = "order-desk-agent";

    internal readonly IStringLocalizer S;

    public AIAgentStartup(IStringLocalizer<AIAgentStartup> stringLocalizer)
    {
        S = stringLocalizer;
    }

    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddAIAgent(AgentName, agent =>
        {
            agent.DisplayText = S["Order Desk Agent"];
            agent.Description = S["Looks up and explains customer orders. Hand it any question about an order's status; pass the order number."];
            agent.Instructions = """
                You answer questions about customer orders.
                - Look the order up with lookupOrder before you answer.
                """;

            // Unregistered tools are skipped; an agent with none of its tools registered is not listed.
            agent.AddTools("lookupOrder");
        });
    }
}
```

The name (letters, digits, `-` and `_`) names the agent's permission, `AccessAIAgent_{name}`. Without a **Description** the agent is not listed.

### Ready-made agent templates

The **New AI Profile** picker still has **Agent** profile templates (category **Site management**), greyed out until their features are on: **Content Agent**, **Workflow Agent** and **AI Operations Agent** from this module, and **Calendar Agent** from Calendars (listed only while Orchard Core AI Agent is on). Each sets `ProfileType: Agent`, `AgentAvailability: OnDemand` and `AllowToolInvocation: true` and lists its tools in `ToolNames`. They still work, but the code-defined agents above replace them. Template front-matter keys are in `orchardcore-ai-profile-templates`.

### Agents or tools

Each delegation costs at least one more completion plus the caller reading the answer, and details can be lost in the hand-off. The default orchestrator already trims large tool sets (scoping above 30 tools, planning above 100). Use an agent when an area needs many tools and its own instructions; tick tools directly when an assistant needs only a few. Never give one profile both an agent and that agent's tools: the **Capabilities** tab hides an agent's tools once the agent is ticked.

Agent profiles can be exposed outside the site:

- **A2A** - every Agent profile is published by the A2A Host feature (`orchardcore-ai-a2a-host`).
- **MCP** - name the profile in `McpServerOptions.Agents` (or set `ExposeAllAgents`) to expose it as an MCP tool (`orchardcore-ai-mcp-server`).

## Security

- **Tools act as the caller.** A tool that changes the site checks the signed-in person's permission, on the item where the admin checks one (for example `deleteContentItem` checks `DeleteContent` on the item, `importOrchardCoreRecipe` **Import Data**), and returns "You are not allowed to use this function." otherwise. No signed-in user means no, so these tools refuse anonymous chats and background runs (a workflow or recipe outside a signed-in person's request).
- **Agents need a permission.** `AccessAnyAIAgent` (**Access any AI agent**, security critical, Administrator by default) or `AccessAIAgent_{name}` (**Access AI agent - *name***). A chat only offers the ticked agents the person may use; visitors who are not signed in, and voice calls and SMS that reach an assistant through a provider webhook, get the **Anonymous** role's agents; API-key and A2A requests get the agents of the user they sign in as. A workflow or background task with no person chatting keeps every agent its profile names, and an **Always available** agent has no permission and runs for everyone, including public widgets, so keep agents that change the site **On demand**.
- **Tool permissions** (`AccessAITool_{toolName}`) still gate only pickers and chat interactions; see `orchardcore-ai-tools`.
- **Approval.** Destructive, External and Security tools, and the write tools registered with `.RequireApproval()` (such as `setHomepage`, `saveCoupon`, `saveDeploymentPlan` and `setDefaultAdminScheme`), ask the user to **Allow** each call in the chat UI and admin widget, also when an agent calls them. Among the older tools these are `deleteContentItem`, `removeContentTypeDefinition`, `removeContentPartDefinition`, `disableSiteFeature`, `disableTenant`, `removeTenant`, `setupTenant`, `applySiteSettings`, `importOrchardCoreRecipe`, `executeNonStartupRecipe`, `createOrUpdateWorkflow`, `sendEmail` and `sendSmsMessage`; `enableSiteFeature` and `createTenant` do not ask. Where nobody can approve, the tool is offered but not run.
- Keep destructive groups (tenants, features, content deletion, recipe import, money tools) on dedicated, tightly permissioned profiles.

## Troubleshooting

| Symptom | Check |
|---|---|
| A module's tools or agents vanished after the upgrade | Turn on **Orchard Core AI Agent**; the module's feature must be on too. |
| A tool group is missing from the picker | Its feature is off, or the editing user lacks the tool permission. |
| A tool answers "You are not allowed to use this function." | The caller lacks the admin permission it checks, is not signed in, or it ran in the background. |
| A tool reports it was not run because it needs approval | It asks for approval and the chat cannot ask (workflow, voice, SMS, MCP). Run it from the chat UI. |
| An agent ticked on an assistant is never used for some people | Grant **Access AI agent - *name*** to their role, or to **Anonymous** for visitors, phone and SMS. |
| Tools disappear from the **Tools** list when an agent is ticked | Expected: the agent already carries them. |
| `createOrUpdateContentItem` produces invalid items | Enable `CrestApps.OrchardCore.Recipes` so `getContentItemSchema` is registered and payloads are validated. |
| An agent is not offered on another profile | It is `AlwaysAvailable` (already included), not of type Agent, or its feature is off. |
| An agent answers without using its tools | **Let this agent use its tools** (`AllowToolInvocation`) is off. |
| A2A clients see no agents | No profile has type Agent, or the A2A Host feature is disabled. |
