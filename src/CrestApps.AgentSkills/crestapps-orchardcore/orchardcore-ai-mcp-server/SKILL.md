---
name: orchardcore-ai-mcp-server
description: Skill for the CrestApps Orchard Core MCP Server feature (CrestApps.OrchardCore.AI.Mcp.Server). Covers the Streamable HTTP endpoint at /mcp and its SessionMode, OpenId, ApiKey and None authentication, opt-in tool exposure on the Exposed tools settings card (McpServerSettings loaded into McpServerOptions with ExposeAllTools, Tools, ExposeAllAgents and Agents), exposing tool instances such as documentation search, MCP prompts and resources with the McpPrompt and McpResource recipe steps, built-in resource types, custom resource types with AddCoreAIMcpResourceType and McpResourceTypeHandlerBase, the AccessMcpServer, ManageMcpServerSettings, ManageMcpPrompts and ManageMcpResources permissions, live IOptionsMonitor settings, and upgrading from releases that exposed every tool. Use this skill when requests mention Orchard Core MCP Server, exposing Orchard Core tools to Claude, VS Code or Copilot, McpServerOptions, ExposeAllTools, MCP prompts or resources, or tools that do not appear for MCP clients.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core MCP Server

The MCP Server feature exposes Orchard Core AI tools, tool instances, prompts, and resources to external MCP clients (IDEs, desktop agents, other AI apps) over the MCP **Streamable HTTP** transport.

## Guidelines

- Feature ID `CrestApps.OrchardCore.AI.Mcp.Server`, from the `CrestApps.OrchardCore.AI.Mcp` package. It depends only on `CrestApps.OrchardCore.AI`. Install the package in the web/startup project.
- **Tool exposure is opt-in.** Nothing is listed or callable until you select tools and tool instances on the **Exposed tools** card, list them in `McpServerOptions.Tools`, or set `ExposeAllTools` to `true`. Prompts and resources are not affected by this switch.
- Don't select or name a tool that asks for approval (`.RequireApproval()`, or a Destructive, External or Security kind): an MCP client can't approve a call. `ExposeAllTools` leaves these out. CrestApps.Core `2.0.0-preview.422` still lists one that is named in `Tools`; later versions never expose it, named or not (see `crestapps-core-mcp`). To offer such a tool on purpose, register it with `.RequireApproval(false)`.
- System tools and hidden tools are never exposed, even with `ExposeAllTools`. Only *selectable* tools (registered with `.Selectable()`) can be exposed.
- Agent profiles are gated separately through `ExposeAllAgents` and `Agents` (configuration only).
- Every exposed tool's own access rule is checked for the calling identity (see `orchardcore-ai-tools`). With `OpenId` the client has the roles of its user or application. With `ApiKey` or `None` it has none, so it can't call a tool that needs a manage permission. Never grant such a permission to Anonymous or Authenticated to work around it. Tool instances have no rule.
- Use `OpenId` in production. `None` is for local development only.
- The settings are read through `IOptionsMonitor<McpServerOptions>`, so saving the card takes effect without a tenant reload.

## Enable the feature

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.AI",
        "CrestApps.OrchardCore.AI.Mcp.Server"
      ],
      "disable": []
    }
  ]
}
```

Enable `CrestApps.OrchardCore.AI.Agent` and other tool-providing features only when you intend to expose their tools, and enable `CrestApps.OrchardCore.AI.ToolInstances` to expose tool instances.

## Endpoint

`routes.MapMcp("mcp")` maps one Streamable HTTP endpoint, relative to the tenant URL prefix, protected by the `McpServerPolicy` authorization policy (schemes `McpApiKey` and `Api`).

| Method | Purpose |
|---|---|
| `POST /mcp` | Send a JSON-RPC message. The reply is a JSON payload or a `text/event-stream`. |
| `GET /mcp` | Open the server-to-client event stream for an established session. |
| `DELETE /mcp` | End the session. |

### Sessions

The MCP SDK 2.x transport is stateless by default, which does not map `GET` and `DELETE` (they answered `405 Method Not Allowed` until #1355). The server now sets the transport's session mode from `OrchardCore:CrestApps:AI:McpServer:SessionMode` (read from configuration only, when the tenant starts):

| `SessionMode` | Behavior |
|---|---|
| `StatefulForInitializeClients` (default) | A client that starts with the `initialize` handshake gets an `Mcp-Session-Id` and can use `GET` and `DELETE`. Clients of the `2026-07-28` protocol revision or later are served without a session and get `405` for `GET` and `DELETE`. |
| `Stateful` | Every client gets a session; newer clients fall back to the `initialize` handshake. |
| `Stateless` | No sessions; `GET` and `DELETE` are not mapped. Use it on several nodes without session affinity. |

A session lives in the memory of the node that created it, so a multi-node site needs session affinity or `Stateless`.

```json
{
  "OrchardCore": {
    "CrestApps": {
      "AI": {
        "McpServer": {
          "SessionMode": "Stateless"
        }
      }
    }
  }
}
```

The deprecated HTTP+SSE transport (`GET /mcp/sse` plus `POST /mcp/message`) is not mapped. Clients that only speak that transport cannot connect.

## Tool exposure

Configure exposure under **Settings > Artificial intelligence** (permission `ManageMcpServerSettings`, granted to Administrator by default). The MCP server fields sit in the shared **Authentication** card and the **Exposed tools** card, which the WebMCP settings also use:

- **Authentication** card: **Authentication type**, **API key**, and **Require access permission**.
- **Exposed tools** card: **Expose all tools** - exposes every tool instance and every selectable tool that neither asks for approval nor is Destructive or Security, and hides the selectors.
- **Tools** and **Tool instances** selectors - list only what the current admin user may access (same selector as the AI Profile editor). Only the checked entries are exposed.

The allow-list is enforced by both the list and the call handlers, so a tool that is not exposed can neither be discovered nor invoked. Each `Tools` entry matches a code-registered tool name, a tool instance's function name, or a tool instance's technical name (case-insensitive).

### Configuration override

These fields are stored as `McpServerSettings` site settings and projected into `McpServerOptions`. The shell configuration section `OrchardCore:CrestApps:AI:McpServer` is bound afterwards and overrides the stored values (the older `OrchardCore:CrestApps:McpServer` section is still read first for backward compatibility).

```json
{
  "OrchardCore": {
    "CrestApps": {
      "AI": {
        "McpServer": {
          "AuthenticationType": "OpenId",
          "RequireAccessPermission": true,
          "ExposeAllTools": false,
          "Tools": [ "searchForContentItems", "orchardcore-docs" ],
          "ExposeAllAgents": false,
          "Agents": [ "research-agent" ]
        }
      }
    }
  }
}
```

| Option | Default | Description |
|---|---|---|
| `AuthenticationType` | `OpenId` | `OpenId`, `ApiKey`, or `None`. |
| `ApiKey` | `null` | Key required in `ApiKey` mode. In the admin settings it is encrypted, or kept in an Orchard Core secret (`McpServerSettings.ApiKeySecretName`) that is read again every 5 seconds. |
| `RequireAccessPermission` | `true` | In `OpenId` mode, also require the `AccessMcpServer` permission. |
| `ExposeAllTools` | `false` | Expose every tool instance and selectable tool, except tools that ask for approval and Destructive or Security ones. |
| `Tools` | `[]` | Allow-list of tool and tool instance names. |
| `ExposeAllAgents` | `false` | Expose every Agent profile as a callable tool. Not on the admin card. |
| `Agents` | `[]` | Allow-list of Agent profile `Name`s. Not on the admin card. |

An exposed agent runs its whole profile (system message, tools, data sources) for any client that passes authentication. Its internal tools are neither filtered by nor exposed through `Tools`.

`searchForContentItems` needs `EditContent`, so only an `OpenId` client whose user or application has a role with that permission can call it. With `ApiKey` or `None` it is refused.

### Example - expose documentation search only

1. Enable `CrestApps.OrchardCore.AI.ToolInstances`.
2. Under **Artificial intelligence > Tool instances**, add one **Documentation search (sitemap)** instance per public site (for example `orchardcore-docs` with base URL `https://docs.orchardcore.net`). See `orchardcore-ai-tool-instances`.
3. Enable the MCP Server and configure authentication.
4. On the **Exposed tools** card, leave **Expose all tools** off and tick only those instances under **Tool instances**.

MCP clients now discover exactly those search tools while every content or management tool stays private.

## Authentication

| Mode | How clients authenticate |
|---|---|
| `OpenId` | Bearer token from the Orchard Core OpenID server (`Api` scheme). Requires `AccessMcpServer` when `RequireAccessPermission` is `true`. |
| `ApiKey` | `Authorization: Bearer <key>`, `Authorization: ApiKey <key>`, or the raw key. |
| `None` | No credentials. Development only. |

Prefer setting `ApiKey` through user secrets or environment variables (`OrchardCore__CrestApps__AI__McpServer__ApiKey`) rather than the admin card in production.

## Client configuration

```json
{
  "mcpServers": {
    "orchard-core": {
      "transport": {
        "type": "http",
        "url": "https://your-orchard-site.com/mcp",
        "headers": {
          "Authorization": "Bearer <token-or-api-key>"
        }
      }
    }
  }
}
```

Send `Accept: application/json, text/event-stream` on `POST /mcp`.

## MCP prompts

Managed under **Artificial intelligence > Model context protocol > Prompts** (permission `ManageMcpPrompts`). A prompt has a **Title**, unique **Name**, optional **Description**, optional **Arguments** (name, title, description, required) referenced in content as `{{argName}}`, and one or more **Messages** with role `user` or `assistant`. Clients call `ListPrompts` and `GetPrompt`.

```json
{
  "steps": [
    {
      "name": "McpPrompt",
      "Prompts": [
        {
          "Prompt": {
            "Name": "summarize",
            "Title": "Summarize",
            "Description": "Summarizes supplied text.",
            "Arguments": [
              { "Name": "text", "Description": "The text to summarize.", "Required": true }
            ]
          },
          "Messages": [
            { "Role": "user", "Content": "Summarize the following text in three bullet points: {{text}}" }
          ]
        }
      ]
    }
  ]
}
```

## MCP resources

Managed under **Artificial intelligence > Model context protocol > Resources** (permission `ManageMcpResources`). **Add resource** lists the registered resource types. The editor takes **Display text**, **Name**, **Path**, **Description**, **MIME type**, and type-specific fields. The URI is built as `{source}://{itemId}/{path}`, and a path with `{variable}` placeholders becomes a templated resource listed by `ListResourceTemplates`.

| Type | Variables | Registered when |
|---|---|---|
| `file` | `{fileName}`, optional `{providerName}` | Always; reads only the tenant's `McpFiles` folder or a registered provider (see below) |
| `media` | `{path}` | `OrchardCore.Media` is enabled |
| `content-item` | `{contentItemId}`, `{contentItemVersionId}` | `OrchardCore.ContentManagement` is enabled |
| `content-type` | `{contentType}` | `OrchardCore.ContentManagement` is enabled |
| `recipe-schema` | none | `CrestApps.OrchardCore.Recipes` is enabled |
| `recipe-step-schema` | `{stepName}` | `CrestApps.OrchardCore.Recipes` is enabled |
| `recipe` | `{recipeName}` | `CrestApps.OrchardCore.Recipes` is enabled |
| `ftp`, `sftp` | `{path}` | See `orchardcore-ai-mcp-resources` |

**Where `file` resources read from.** Without `{providerName}`, a `file` resource reads only from the tenant's `App_Data/Sites/{tenant}/McpFiles` folder. Create the folder and put in it only the files to share; until it exists nothing is found. Paths that leave the folder and dot-prefixed, hidden or system files are refused. A `{providerName}` template variable (the client supplies the value) selects a provider registered in code with `McpFileProviderOptions` (`CrestApps.OrchardCore.AI.Mcp.Services`); an unknown name is not found. A literal name in the template, such as `handbook/{fileName}`, does not select a provider: it is only part of the path. Earlier versions read from the web host's content root, so move the shared files into `McpFiles` when upgrading.

```csharp
services.Configure<McpFileProviderOptions>(options =>
{
    options.AddProvider("handbook", sp => new PhysicalFileProvider("/srv/handbook"));
});
```

The MCP client picks the file name, so every file a provider can reach is readable by every client allowed to read resources. Never register the content root or the application data folder (they hold `appsettings.json`, connection strings, keys and every tenant's database).

```json
{
  "steps": [
    {
      "name": "McpResource",
      "Resources": [
        {
          "Source": "recipe-step-schema",
          "DisplayText": "Recipe step schema",
          "Resource": {
            "Uri": "{stepName}",
            "Name": "recipe-step-schema",
            "Description": "JSON schema for one recipe step.",
            "MimeType": "application/json"
          }
        }
      ]
    }
  ]
}
```

`Resource.Uri` accepts either the path portion (expanded to `{source}://{itemId}/{path}` on import) or a full URI that already uses the source scheme. The resource title is always taken from `DisplayText`.

## Custom resource type

```csharp
using CrestApps.Core.AI.Mcp;
using CrestApps.Core.AI.Mcp.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using ModelContextProtocol.Protocol;
using OrchardCore.Modules;

[RequireFeatures("CrestApps.OrchardCore.AI.Mcp.Server")]
public sealed class Startup : StartupBase
{
    internal readonly IStringLocalizer S;

    public Startup(IStringLocalizer<Startup> stringLocalizer)
    {
        S = stringLocalizer;
    }

    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddCoreAIMcpResourceType<DatabaseResourceTypeHandler>("database", entry =>
        {
            entry.DisplayName = S["Database"];
            entry.Description = S["Query data from databases."];
            entry.SupportedVariables =
            [
                new McpResourceVariable("table") { Description = S["The database table name."] },
                new McpResourceVariable("id") { Description = S["The row ID to fetch."] },
            ];
        });
    }
}

public sealed class DatabaseResourceTypeHandler : McpResourceTypeHandlerBase
{
    public DatabaseResourceTypeHandler()
        : base("database")
    {
    }

    protected override Task<ReadResourceResult> GetResultAsync(
        McpResource resource,
        IReadOnlyDictionary<string, string> variables,
        CancellationToken cancellationToken)
    {
        variables.TryGetValue("table", out var table);
        variables.TryGetValue("id", out var id);

        // Query your data source here and return its contents.
        return Task.FromResult(CreateErrorResult(resource.Resource.Uri, "Not implemented."));
    }
}
```

The base class also offers `SanitizePath` (rejects traversal sequences) and `IsTextMimeType`. Add an `McpResource` display driver gated on `entry.Source` when the type needs its own fields.

## Deployment

With `OrchardCore.Deployment` enabled, the **MCP prompts** and **MCP resources** export steps appear under the **Artificial intelligence** category of the deployment-plan editor. With **CrestApps Recipes** (`CrestApps.OrchardCore.Recipes`) enabled, the `McpPrompt` and `McpResource` recipe steps have JSON schemas.

## Related features

- **WebMCP** (`orchardcore-ai-webmcp`) gives the same selectable tool catalog to AI agents in the signed-in user's browser through `document.modelContext`, with its own **WebMCP** selection card and lists only the tools the user may pick. Use it instead of the MCP Server when the agent runs in the browser.
- **NLWeb** (`orchardcore-nlweb`) adds the `ask` tool, which can be selected on the **Exposed tools** card to let MCP clients ask the site natural-language questions.

## Admin lists

The Prompts and Resources pages use Orchard Core's `AdminList` shape (list names `McpPrompts` and `McpResources`), so they follow the site's List or Grid layout. See `orchardcore-admin-lists` to add columns with `IAdminListColumnsProvider`.

## Upgrading from 2.x

- Releases before opt-in exposure listed every registered tool. After upgrading, MCP clients see **no tools** until you opt them in on the **Exposed tools** card, populate `Tools`, or set `ExposeAllTools: true`.
- `ExposeAllTools` never exposes system or hidden tools.
- Saving the MCP Server settings no longer releases the tenant. Custom code that read `McpServerOptions` through `IOptions<T>` keeps the first value forever; switch to `IOptionsMonitor<McpServerOptions>.CurrentValue` (or `IOptionsSnapshot<T>` in a scoped service).
- Move configuration from `OrchardCore:CrestApps:McpServer` to `OrchardCore:CrestApps:AI:McpServer`.

## Troubleshooting

| Symptom | Check |
|---|---|
| Client connects but lists no tools | Tools are opt-in. Select them on the **Exposed tools** card or set `ExposeAllTools`. |
| A tool is missing even with `ExposeAllTools` | It is a system or hidden tool, it asks for approval, or its providing feature is disabled. |
| Tool listed but the call fails or is skipped | The calling identity doesn't meet the tool's own access rule, or the tool asks for approval, which an MCP client can't give. With `ApiKey` or `None` the client has no roles. |
| 401 or 403 | Authentication type and credentials do not match, or `AccessMcpServer` is missing in `OpenId` mode. |
| Legacy SSE client cannot connect | Point it at `/mcp` with a Streamable HTTP transport. |
| `GET /mcp` or `DELETE /mcp` answers `405` | The client uses no session (`2026-07-28` revision or later, or `SessionMode` is `Stateless`). Only session clients can use them. |
| `appsettings.json` value ignored | Use `OrchardCore:CrestApps:AI:McpServer`; configuration changes need an app restart. |
