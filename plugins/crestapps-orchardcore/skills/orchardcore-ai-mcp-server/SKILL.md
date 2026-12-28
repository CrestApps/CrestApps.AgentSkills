---
name: orchardcore-ai-mcp-server
description: Skill for the CrestApps Orchard Core MCP Server feature (CrestApps.OrchardCore.AI.Mcp.Server). Covers the Streamable HTTP endpoint at /mcp and its SessionMode, OpenId, ApiKey and None authentication, the hashed settings key and the role it acts as, OpenID token audience and protected resource metadata, allowed hosts and origins, opt-in exposure of tools, tool instances, agents, prompts and resources (McpServerSettings loaded into McpServerOptions), the McpPrompt and McpResource recipe steps, built-in resource types, custom resource types with AddCoreAIMcpResourceType and McpResourceTypeHandlerBase, the AccessMcpServer and ManageMcpServerSettings permissions, the ai-mcp-server rate-limit group, and upgrading from releases that exposed everything. Use this skill when requests mention Orchard Core MCP Server, exposing Orchard Core tools to Claude, VS Code or Copilot, McpServerOptions, ExposeAllTools, MCP prompts or resources, or tools that do not appear for MCP clients.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core MCP Server

The MCP Server feature exposes Orchard Core AI tools, tool instances, prompts, and resources to external MCP clients (IDEs, desktop agents, other AI apps) over the MCP **Streamable HTTP** transport.

## Guidelines

- Feature ID `CrestApps.OrchardCore.AI.Mcp.Server`, from the `CrestApps.OrchardCore.AI.Mcp` package. It depends only on `CrestApps.OrchardCore.AI`. Install the package in the web/startup project.
- **Tool exposure is opt-in.** Nothing is listed or callable until you select tools and tool instances on the **Exposed tools** card, list them in `McpServerOptions.Tools`, or set `ExposeAllTools` to `true`. Prompts and resources are opt-in too, on the **Exposed prompts and resources** card.
- A tool or tool instance that asks for approval (`.RequireApproval()`, or a Destructive, External or Security kind) is never exposed, even when `Tools` names it, and the selectors don't list it: an MCP client can't approve a call. To offer your own tool on purpose, register it with `.RequireApproval(false)`.
- System tools and hidden tools are never exposed, even with `ExposeAllTools`. Only *selectable* tools (registered with `.Selectable()`) can be exposed.
- Agent profiles are gated separately through `ExposeAllAgents` and `Agents` (configuration only).
- Every exposed tool's own access rule is checked for the calling identity (see `orchardcore-ai-tools`). With `OpenId` the client has the roles of its user or application. With `ApiKey` it is a visitor, or acts as the role you choose for the settings key. With `None` it is a visitor. Never grant a manage permission to Anonymous or Authenticated to work around it. Tool instances, agents, prompts and resources have their own **Who may use it** rule, checked the same way when they are listed and when they are used.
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

- **Authentication** card: **Authentication type**, **API key**, **The settings key acts as**, and **Require access permission**.
- **Exposed tools** card: **Expose all tools except destructive and security ones** - exposes every other tool instance and selectable tool that doesn't ask for approval, and hides the selectors. Only a user with **Access any AI tool** can change it.
- **Tools** and **Tool instances** selectors - list only what the current admin user may pick (same selector as the AI Profile editor). An entry someone with more access ticked stays, greyed out.
- **Exposed prompts and resources** card: tick the prompts and resources clients may list and use, or turn on **Expose all prompts** or **Expose all resources**.
- **Hosts and origins** card: see [Hosts, origins and OpenID tokens](#hosts-origins-and-openid-tokens).

The allow-list is enforced by both the list and the call handlers, so a tool that is not exposed can neither be discovered nor invoked. Each `Tools` entry matches a code-registered tool name, a tool instance's function name, or a tool instance's technical name (case-insensitive).

A recipe sets the same values:

```json
{
  "steps": [
    {
      "name": "Settings",
      "McpServerSettings": {
        "AuthenticationType": "ApiKey",
        "ApiKeyHash": "<lowercase hex SHA-256 of the key>",
        "KeyRoleName": "MCP client",
        "ExposeAllTools": false,
        "Tools": [ "searchForContentItems", "orchardcore-docs" ],
        "ExposeAllPrompts": false,
        "Prompts": [ "summarize" ],
        "ExposeAllResources": false,
        "Resources": [ "<resource id>" ],
        "AllowedHosts": [ "example.com" ],
        "AllowedOrigins": []
      }
    }
  ]
}
```

`Prompts` holds prompt names and `Resources` holds resource ids. `ApiKey` in plain text is accepted too; the import keeps only its hash.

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
| `ApiKey` | `null` | Key required in `ApiKey` mode, compared as given; it wins over the key of the settings page. The settings page keeps only the key's SHA-256 hash (`McpServerSettings.ApiKeyHash`), or reads it from an Orchard Core secret (`ApiKeySecretName`) that is read again every 5 seconds. |
| `RequireAccessPermission` | `true` | In `OpenId` mode, also require the `AccessMcpServer` permission. |
| `ExposeAllTools` | `false` | Expose every tool instance and selectable tool, except tools that ask for approval and Destructive or Security ones. |
| `Tools` | `[]` | Allow-list of tool and tool instance names. |
| `ExposeAllAgents` | `false` | Expose every Agent profile as a callable tool. Not on the admin card. |
| `Agents` | `[]` | Allow-list of Agent profile `Name`s. Not on the admin card. |
| `ExposeAllPrompts`, `Prompts` | `false`, `[]` | Every prompt, or the named ones. |
| `ExposeAllResources`, `Resources` | `false`, `[]` | Every resource, or the ones with these ids. |
| `AllowedHosts`, `AllowedOrigins` | `[]` | Hosts the server answers to, and web origins that may call it. |

An exposed agent runs its whole profile (system message, data sources, tools) for a client its **Who may use it** rule lets in; by default that needs `AccessAIAgent_{name}`. The agent's internal tools aren't filtered by `Tools`, but each one is still checked for the same client.

`searchForContentItems` needs `EditContent`, so only a client whose user, application or key role holds that permission sees it. With `None`, or with a key that acts as a visitor, it is not listed.

### Example - expose documentation search only

1. Enable `CrestApps.OrchardCore.AI.ToolInstances`.
2. Under **Artificial intelligence > Tool instances**, add one **Documentation search (sitemap)** instance per public site (for example `orchardcore-docs` with base URL `https://docs.orchardcore.net`). See `orchardcore-ai-tool-instances`.
3. Enable the MCP Server and configure authentication.
4. On each instance's **Who may use it** card, choose **Anyone** for a public site, or grant the instance's own permission to the role your clients sign in with.
5. On the **Exposed tools** card, leave the expose-all option off and tick only those instances under **Tool instances**.

MCP clients now discover exactly those search tools while every content or management tool stays private.

## Authentication

| Mode | How clients authenticate |
|---|---|
| `OpenId` | Bearer token issued for this server (`Api` scheme; see below). Requires `AccessMcpServer` when `RequireAccessPermission` is `true`. |
| `ApiKey` | `Authorization: Bearer <key>`, `Authorization: ApiKey <key>`, or the raw key. |
| `None` | No credentials. Development only. |

On the settings page a key needs at least 32 characters. **Generate** creates one and shows it once; copy it before you save, because it can't be shown again. A shorter key from a recipe or configuration still works, but logs a warning.

A client with the key is a visitor unless **The settings key acts as** names a role. Create a role for MCP clients with only the permissions their tools need (see "Run AI work as a role" in `orchardcore-ai-tools`). The API keys of the AI API (`cak_`, `cpk_`) are not accepted here.

### Hosts, origins and OpenID tokens

- **Allowed hosts** protects against DNS rebinding: once one is listed, a request under another host is refused. **Allowed origins** lists the web origins whose pages may call the server; another `Origin` gets `403`. Clients that are not browsers send no `Origin` and are not affected.
- In `OpenId` mode, the token's audience (`aud`) must be the server's URL, such as `https://example.com/mcp` with the tenant's path, or the **Token audience** of the **Hosts and origins** card (`OpenIdAudience`). Another audience gets `401` with `error="invalid_token"`. In Orchard Core's OpenID server, add a scope whose resource is that URL and let the client application request it.
- The server learns its own URL from the site's **Base URL** (**Settings > General**), or from the request when **Allowed hosts** is set. Until one of these or a token audience is set, every token is refused; the settings page warns about it.
- OAuth protected resource metadata is published at `/.well-known/oauth-protected-resource/mcp`, and a `401` points to it. **Scopes** (`OpenIdScopes`) and **Authorization server** (`OpenIdAuthorizationServer`, this site when empty) fill it.

### Rate limit

With `OrchardCore.RateLimits` on, each caller may make 600 calls a minute, then gets `429`. A **Group** policy for `ai-mcp-server` sets a stricter limit. Clients that send a key or token are counted by IP address.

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

Managed under **Artificial intelligence > Model context protocol > Prompts** (permission `ManageMcpPrompts`). A prompt has a **Title**, unique **Name**, optional **Description**, optional **Arguments** (name, title, description, required) referenced in content as `{{argName}}`, and one or more **Messages** with role `user` or `assistant`. Clients call `ListPrompts` and `GetPrompt`. A client gets a prompt only when it is picked on the **Exposed prompts and resources** card and its **Who may use it** rule (`McpCapabilityAccessMetadata`, by default `AccessMcpPrompt_{id}`) lets the client in.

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

Managed under **Artificial intelligence > Model context protocol > Resources** (permission `ManageMcpResources`). **Add resource** lists the registered resource types. The editor takes **Display text**, **Name**, **Path**, **Description**, **MIME type**, and type-specific fields. The URI is built as `{source}://{itemId}/{path}`, and a path with `{variable}` placeholders becomes a templated resource listed by `ListResourceTemplates`. Like a prompt, a resource must be picked on the **Exposed prompts and resources** card and its **Who may use it** rule (by default `AccessMcpResource_{id}`) must let the client in. A resource can't take the id of another resource as its name.

| Type | Variables | Registered when |
|---|---|---|
| `file` | `{fileName}`, optional `{providerName}` | Always; reads only the tenant's `McpFiles` folder or a registered provider (see below) |
| `media` | `{path}` | `OrchardCore.Media` is enabled. Checks the caller's folder permissions while **Secure Media** is on; without it media files are public |
| `content-item` | `{contentItemId}`, `{contentItemVersionId}` | `OrchardCore.ContentManagement` is enabled. Only items the caller may view; drafts and older versions need preview or edit rights |
| `content-type` | `{contentType}` | `OrchardCore.ContentManagement` is enabled. Published items the caller may view |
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
- Prompts and resources used to be listed for every client. They are opt-in now: pick them on the **Exposed prompts and resources** card and check their **Who may use it** card.
- A stored API key is replaced with its hash, so clients keep their key. It acts as a visitor: choose a role under **The settings key acts as** for tools that need a permission.
- `OpenId` clients need a token issued for the server's URL. Set the site's **Base URL**, or a **Token audience** your tokens already carry.
- `ExposeAllTools` never exposes system or hidden tools, nor Destructive, Security or approval ones.
- Saving the MCP Server settings no longer releases the tenant. Custom code that read `McpServerOptions` through `IOptions<T>` keeps the first value forever; switch to `IOptionsMonitor<McpServerOptions>.CurrentValue` (or `IOptionsSnapshot<T>` in a scoped service).
- Move configuration from `OrchardCore:CrestApps:McpServer` to `OrchardCore:CrestApps:AI:McpServer`.

## Troubleshooting

| Symptom | Check |
|---|---|
| Client connects but lists no tools | Tools are opt-in. Select them on the **Exposed tools** card or set `ExposeAllTools`. Only tools the client may call are listed. |
| Client lists no prompts or resources | Pick them on the **Exposed prompts and resources** card, and check their **Who may use it** rule. |
| A tool is missing even with `ExposeAllTools` | It is a system or hidden tool, it asks for approval, or its providing feature is disabled. |
| A selected tool is missing for one client | The client's user, application or key role doesn't meet the tool's rule or the instance's **Who may use it** rule. With `None`, or a key without a role, the client is a visitor. |
| 401 with `invalid_token` | The token's audience is not the server's URL or the **Token audience**, or the site has no **Base URL**, allowed hosts or token audience. |
| 401 or 403 | Authentication type and credentials do not match, `AccessMcpServer` is missing in `OpenId` mode, or the `Origin` or host is not allowed. |
| Legacy SSE client cannot connect | Point it at `/mcp` with a Streamable HTTP transport. |
| `GET /mcp` or `DELETE /mcp` answers `405` | The client uses no session (`2026-07-28` revision or later, or `SessionMode` is `Stateless`). Only session clients can use them. |
| `appsettings.json` value ignored | Use `OrchardCore:CrestApps:AI:McpServer`; configuration changes need an app restart. |
