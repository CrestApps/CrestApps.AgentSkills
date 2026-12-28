---
name: orchardcore-ai-agent
description: Skill for the CrestApps Orchard Core AI Agent module (CrestApps.OrchardCore.AI.Agent) and agent profiles. Covers the feature every CrestApps AI tool and agent needs, the Orchard-aware tools for almost everything an admin can do, the agents each feature brings (Content, Workflow, User Access, Orders, Contact Center and others) registered with AddAIAgent, the Access AI agent permissions, AI profiles of type Agent with AgentMetadata Availability and AllowToolInvocation, AgentInvocationMetadata, the agent profile templates, agents versus tools, exposing agents through A2A and MCP, and who may call agent tools. Use this skill when requests mention AI Agent tools, natural-language site management, agent profiles, Let this agent use its tools, an agent missing for a role, a ready-made agent, AIFeatureIds.Agent, searchForContentItems, createOrUpdateContentItem, importOrchardCoreRecipe or listRecords.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core AI Agent

The AI Agent module registers Orchard-aware tools that let an AI profile do almost everything an admin can do, in natural language, and turns on the tools and agents of every other CrestApps module. Agent **profiles** (profiles of type Agent) are a separate concept that comes from the base AI module and can use these tools.

## Guidelines

- Feature ID `CrestApps.OrchardCore.AI.Agent`; it depends on `CrestApps.OrchardCore.AI` and `CrestApps.OrchardCore.Recipes`. Install `CrestApps.OrchardCore.AI.Agent` in the web/startup project.
- **Every CrestApps module's AI tools and agents need this feature** and the module's own feature. Without it, only the tools a live call or text adds, the documents and memory tools, and AI features that aren't tools work.
- Each tool group registers only when its Orchard Core feature is enabled.
- Almost every tool is **selectable**: it appears grouped by category in the **Tools** section of the **Capabilities** tab, and nothing runs until a profile, template, or interaction selects it.
- `getContentItemSchema` is a **system** tool (auto-included, never in pickers). `createOrUpdateContentItem` depends on it and `importOrchardCoreRecipe` depends on `getOrchardCoreRecipeJsonSchema`, so selecting the main tool brings in its schema tool.
- Every tool declares who may call it: the permission of the matching admin action, checked before each call for the person chatting. Still attach management tools only to profiles that trusted people can query (see `orchardcore-ai-tools`).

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

Add `OrchardCore.Tenants`, `OrchardCore.Email`, `OrchardCore.Sms`, `OrchardCore.Notifications`, or `CrestApps.OrchardCore.AI.Chat.Analytics` only when you want those tool groups.

## Tool catalog

| Group | Requires | Tools |
|---|---|---|
| System and AI profiles | Base feature | `listTimeZones`, `listAIProfiles`, `viewAIProfile` |
| AI Conversations | Base feature | `listAIConversations` (every channel, newest first, by profile, status and time), `viewAIConversation` (transcript, variables, extracted fields, analysis, evaluations, flow stages), `getAIContactMemory` |
| AI Quality | `CrestApps.OrchardCore.AI.Quality` | `summarizeAIQuality`, `listAITestCases`, `runAITests`, `listAIAlerts` |
| Recipes | `OrchardCore.Recipes.Core` | `applySiteSettings`, `getOrchardCoreRecipeJsonSchema`, `listOrchardCoreRecipeStepsAndSchemas`, `importOrchardCoreRecipe`, `listNonStartupRecipes`, `executeNonStartupRecipe` |
| Tenants | `OrchardCore.Tenants` | `listStartupRecipes`, `createTenant`, `getTenant`, `listTenant`, `enableTenant`, `disableTenant`, `removeTenant`, `reloadTenant`, `setupTenant` |
| Content | `OrchardCore.Contents` | `searchForContentItems`, `listContentItems`, `getContentItem`, `getSampleContentItemForContentType`, `publishContentItem`, `unpublishContentItem`, `getContentItemById`, `deleteContentItem`, `cloneContentItem`, `createOrUpdateContentItem`, `getLinkForContentItem`, and the version, draft and owner tools |
| Content schema (system) | `OrchardCore.Contents` + `CrestApps.OrchardCore.Recipes` | `getContentItemSchema` |
| Content definitions | `OrchardCore.ContentTypes` | `getContentTypeDefinition`, `getContentPartDefinition`, `listContentTypesDefinitions`, `listContentPartsDefinitions`, `listContentFieldDefinitions` |
| Content definition changes | `OrchardCore.ContentTypes` + `OrchardCore.Recipes.Core` | `removeContentTypeDefinition`, `removeContentPartDefinition`, `applyContentTypeDefinitionFromRecipe` |
| Features | `OrchardCore.Features` | `disableSiteFeature`, `enableSiteFeature`, `searchSiteFeature`, `listSiteFeature`, `getSiteFeature` |
| Notifications | `OrchardCore.Notifications` | `sendNotification` |
| Email | `OrchardCore.Email` | `sendEmail` |
| SMS | `OrchardCore.Sms` | `sendSmsMessage` |
| Users | `OrchardCore.Users` | `getUserInfo`, `searchForUsers` |
| Roles | `OrchardCore.Roles` | `getRoleInfo` |
| Workflows | `OrchardCore.Workflows` | `getWorkflowType`, `listWorkflowTypes` |
| Workflow changes | `OrchardCore.Workflows` + `OrchardCore.Recipes.Core` | `createOrUpdateWorkflow`, `listWorkflowActivities` |
| Analytics | `CrestApps.OrchardCore.AI.Chat.Analytics` | `queryChatSessionMetrics` |
| Jobs | `OrchardCore.Jobs` | `listJobs` (schedules, next start and last run; the result and log of one run by job name or run ID), `runJob` (asks for approval) |
| Background tasks | `OrchardCore.BackgroundTasks` | `listBackgroundTasks`, `runBackgroundTask` (asks for approval) |
| Site settings, admin pages, records | Base feature | `listSiteSettingsGroups`, `getSiteSettings`, `updateSiteSettings`, `findAdminPage`, and the generic `listRecords`, `getRecord`, `saveRecord`, `deleteRecord` |

More groups cover menus, taxonomies, media, sitemaps, search indexes, queries, user accounts, roles and permissions, OpenID, rate limits, secrets (never their values), audit trail, deployment plans, URL rewriting, translations, workflow design and instances, and the AI modules' own setup. All names by feature are in the [tool catalog](../orchardcore-ai-tools/references/tool-catalog.md).

`listWorkflowActivities` takes no parameters and returns every workflow activity with its name, display text,
category and whether it is an event or a task.

### Jobs and background tasks

Most background work of the CrestApps modules is a job, which Orchard Core runs once per site. Only work every server has to do, live-call work and one-time upgrades are background tasks. Look with `listJobs` first; `listBackgroundTasks` doesn't see jobs.

- `listJobs` needs `ViewJobs`; `runJob` needs `ManageJobs` and the permission the job itself declares (`JobDescriptor.Permission`). Without both, `listJobs` leaves out the result and the log.
- `runJob` takes one job name and no parameters. It refuses a job with `CanRunManually` false, and returns the active run instead of queuing a second one from the chat.
- The run starts once the reply is complete, so check it with `listJobs` and the returned `runId` in a later message.
- `lastRun` is the last run a schedule or `runJob` started. **Run now** runs are only under **Tools** → **Jobs** → **Runs**. `lastRunDeleted` usually means success: many jobs don't keep the runs that succeeded.

### Schema-driven writes

- Call `getOrchardCoreRecipeJsonSchema` before `importOrchardCoreRecipe`. It returns the root `{ "steps": [...] }` schema and can expand one step while still listing every valid step name. Recipe steps contributed by enabled features (including CrestApps steps such as `Customers` or `IndexUsers`) are listed by these tools and by the MCP recipe-step resource.
- Call `getContentItemSchema` for the parent and nested content types before `createOrUpdateContentItem`, and send nested items (`BagPart`, `FlowPart`, widgets) inside the parent payload. With `CrestApps.OrchardCore.Recipes` enabled the payload is validated against the content type's recipe schema and corrective guidance is returned when it does not match.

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
      "Profiles": [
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

### Agents the features bring

Each feature brings its own agents, registered in code with at most 20 tools each. They are listed, unticked, under **Agents** on the **Capabilities** tab of profiles, templates and chat interactions while their feature and this one are on. Their instructions and tools can't be changed; create an **Agent** profile for your own.

| Area | Agent names |
| --- | --- |
| Orchard Core | `content-agent`, `content-type-agent`, `site-structure-agent`, `media-agent`, `seo-agent`, `search-agent`, `user-access-agent`, `security-agent`, `site-configuration-agent`, `tenant-agent`, `deployment-agent`, `workflow-agent`, `admin-design-agent`, `admin-inbox-agent` |
| AI | `ai-profiles-agent`, `ai-models-agent`, `ai-integrations-agent`, `ai-operations-agent`, `ai-knowledge-agent` |
| Commerce | `shop-agent`, `catalog-agent`, `inventory-agent`, `orders-agent`, `payments-agent`, `fulfillment-agent`, `transactions-agent`, `invoicing-agent`, `subscriptions-agent`, `bookings-agent`, `marketing-agent` |
| CRM and contact center | `crm-agent`, `omnichannel-setup-agent`, `customer-service-agent`, `contact-center-setup-agent`, `contact-center-supervisor-agent`, `contact-center-workspace-agent`, `visitor-help-agent` |
| Operations | `calendar-agent`, `calendar-setup-agent`, `work-orders-agent`, `dispatch-agent`, `field-service-setup-agent`, `workforce-scheduling-agent`, `workforce-requests-agent`, `workforce-planning-agent`, `time-and-attendance-agent`, `my-work-agent` |
| People, data and platform | `customer-agent`, `account-agent`, `staff-agent`, `skills-agent`, `reports-agent`, `report-builder-agent`, `data-connectors-agent`, `webhooks-agent`, `learning-tutor-agent`, `surveys-agent`, `seo-page-agent` (the SEO Expert), `tenant-hierarchy-agent`, `parent-tenants-agent` |

In a recipe, tick them by name in the profile's `AgentInvocationMetadata`:

```json
{
  "steps": [
    {
      "name": "AIProfile",
      "Profiles": [
        {
          "Name": "admin-assistant",
          "Properties": {
            "AgentInvocationMetadata": { "Names": [ "content-agent", "workflow-agent" ] }
          }
        }
      ]
    }
  ]
}
```

Ticking an agent hides and unticks the tools it already has. The older profile templates **Content agent**, **Workflow agent**, **AI operations agent** and **Calendar agent** in the **New AI profile** picker still work, but these agents replace them. Template keys are in `orchardcore-ai-profile-templates`.

### Who may use an agent

Chatting with an assistant doesn't give a person its agents. The assistant offers an agent only to callers its rule lets in. An agent profile sets the rule on its **Who may use it** card (`AIAgentAccessMetadata`: `Callers`, `Permissions`, `Kind`, `RequiresApproval`; see "Tools configured as data" in `orchardcore-ai-tools`).

- By default the agent needs **Access AI agent - *agent name*** (`AccessAIAgent_{name}`). The **Roles** page lists that permission only while the rule falls back to it. **Access any AI agent** (`AccessAnyAIAgent`, security critical, administrators by default) covers every agent.
- Anyone may use the **Shop agent** and the **Visitor help agent**; signed-in users may use the **Learning tutor agent** and **My work agent**. The other agents the features bring need their own permission.
- An **Always available** agent follows its rule too: it is offered to every profile, for the callers it lets in.
- A workflow, a post-session task, a texter or a caller is a visitor, unless a role is chosen for the work.
- The agent's tools still check the person, so a role needs the agent and the permissions of its work.

### Register an agent in your module

```csharp
[RequireFeatures(AIFeatureIds.Agent)]
public sealed class AIAgentStartup : StartupBase
{
    internal readonly IStringLocalizer S;

    public AIAgentStartup(IStringLocalizer<AIAgentStartup> stringLocalizer)
    {
        S = stringLocalizer;
    }

    public override void ConfigureServices(IServiceCollection services)
        => services.AddAIAgent("inspections-agent", agent =>
        {
            agent.DisplayText = S["Inspections agent"];
            agent.Description = S["Finds and books inspections. Hand it any job about inspections, with the customer and date the user gave."];
            agent.Instructions = """
                You work with the site's inspections.
                - Read an inspection before you change it.
                """;

            agent.AddTools(ListInspectionsTool.TheName, BookInspectionTool.TheName);
            // Lookups the agent needs, such as names to IDs.
            agent.AddSupportingTools("findParty");

            // Who may use it. Without Callers or Permissions it needs AccessAIAgent_inspections-agent.
            agent.Permissions.Add("ManageInspections");
        });
}
```

For an agent anyone or every signed-in user may use, set `agent.Callers` to `AIToolCallers.Anyone` or `AIToolCallers.SignedInUsers` (`CrestApps.Core.AI.Tooling`). `AddAIAgent` is in `CrestApps.Core.AI.Agents`; `AIFeatureIds` is in `CrestApps.OrchardCore`. A name takes letters, digits, `-` and `_` only. A tool whose feature is off is skipped. Give the agent the lookups its jobs need: the model can't guess IDs.

### Agents or tools

Each delegation costs at least one more completion plus the caller reading the answer, and details can be
lost in the hand-off. The default orchestrator already trims large tool sets (scoping above 30 tools,
planning above 100). Use an agent when an area needs many tools and its own instructions; tick tools directly
when an assistant needs only a few. Never give one profile both an agent and that agent's tools.

Agent profiles can be exposed outside the site:

- **A2A** - the A2A Host feature publishes the agents picked on its settings card (`orchardcore-ai-a2a-host`).
- **MCP** - name the profile in `McpServerOptions.Agents` (or set `ExposeAllAgents`) to expose it as an MCP tool (`orchardcore-ai-mcp-server`).

The agent's rule is checked for those clients too.

## Security

- Every tool declares its access rule (see `orchardcore-ai-tools`), checked for the person chatting before each call, in the profile and in every agent it calls. A tool without a rule is refused.
- Visitors, workflows, background tasks and MCP clients without a user can call only the tools for anyone and those for what every visitor may do, unless a role is chosen for the work (see "Run AI work as a role" in `orchardcore-ai-tools`).
- `sendEmail`, `sendSmsMessage` and `sendNotification` need **Send e-mail to any address with AI tools** (`SendEmailWithAITools`), **Send SMS to any phone number with AI tools** (`SendSmsWithAITools`) and **Send notifications to users with AI tools** (`SendNotificationsWithAITools`). Without the permission, `sendSmsMessage` can only text the customer of the current phone or text conversation.
- Never give a manage permission to **Anonymous** or **Authenticated** to make a tool work.
- An **Always available** agent is offered to every profile on the site. Keep agents that change the site **On demand**.
- Tools that delete, disable, import, publish, send, or change access ask the user to **Allow** each call. Where nobody can answer (workflows, SMS, voice, MCP), they don't run.
- The content tools check nested items as well: saving needs edit permission on each securable item inside, and delete permission on each one a save removes. An owner or author in the payload is ignored.
- Guards that aren't permissions stay: secret arguments are refused, `updateSiteSettings` refuses security, sign-in, MCP, A2A and WebMCP settings, an assistant can't change itself, and a profile visitors can reach gains only tools marked safe for anyone.

## Troubleshooting

| Symptom | Check |
|---|---|
| A tool group is missing from the picker | Its Orchard Core feature or this one is disabled, or the editing user lacks the permission the tool needs. |
| `createOrUpdateContentItem` produces invalid items | Enable `CrestApps.OrchardCore.Recipes` so `getContentItemSchema` is registered and payloads are validated. |
| An agent is not offered on another profile | It is `AlwaysAvailable` (already included) or not of type Agent. |
| An agent isn't offered in the chat | Its **Who may use it** rule doesn't let the person in; by default their role needs **Access AI agent - *agent name***. |
| An agent's call is refused | The person lacks the permission of that tool. |
| An agent answers without using its tools | **Let this agent use its tools** (`AllowToolInvocation`) is off. |
| A2A clients see no agents | The A2A Host feature is disabled, no agent is picked on the **A2A host** card, or the agents' rules don't let the client in. |
