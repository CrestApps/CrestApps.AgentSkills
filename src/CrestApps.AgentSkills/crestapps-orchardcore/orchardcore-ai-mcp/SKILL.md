---
name: orchardcore-ai-mcp
description: Overview skill for Model Context Protocol (MCP) support in Orchard Core through the CrestApps.OrchardCore.AI.Mcp module. Covers choosing between the MCP client features (CrestApps.OrchardCore.AI.Mcp for remote SSE servers, CrestApps.OrchardCore.AI.Mcp.Stdio for local process servers) and the MCP Server feature (CrestApps.OrchardCore.AI.Mcp.Server with opt-in tool exposure), the FTP and SFTP resource modules, the browser-side WebMCP module (CrestApps.OrchardCore.AI.WebMcp), the Model Context Protocol admin screens (MCP Hosts, Prompts, Resources), permissions, the McpConnection, McpPrompt and McpResource recipe steps, deployment steps, and a combined setup recipe. Use this skill when requests mention Orchard Core MCP in general, configuring MCP integration, picking the right MCP feature, or an end-to-end MCP setup, then switch to orchardcore-ai-mcp-client, orchardcore-ai-mcp-server, orchardcore-ai-mcp-resources or orchardcore-ai-webmcp for details.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core Model Context Protocol (MCP)

The [Model Context Protocol](https://modelcontextprotocol.io/introduction) is an open standard for connecting LLM applications to tools and data. The `CrestApps.OrchardCore.AI.Mcp` package lets Orchard Core act as an MCP **client** (use tools hosted elsewhere) and as an MCP **server** (offer Orchard Core tools, prompts, and resources to other AI apps).

## Pick the right feature

| Goal | Feature ID | Skill |
|---|---|---|
| Call tools on a remote MCP server over HTTP | `CrestApps.OrchardCore.AI.Mcp` | `orchardcore-ai-mcp-client` |
| Run a local MCP server process (for example Docker) | `CrestApps.OrchardCore.AI.Mcp.Stdio` | `orchardcore-ai-mcp-client` |
| Let IDEs and AI apps call Orchard Core tools, prompts, resources | `CrestApps.OrchardCore.AI.Mcp.Server` | `orchardcore-ai-mcp-server` |
| Expose FTP/FTPS files as MCP resources | `CrestApps.OrchardCore.AI.Mcp.Resources.Ftp` | `orchardcore-ai-mcp-resources` |
| Expose SFTP files as MCP resources | `CrestApps.OrchardCore.AI.Mcp.Resources.Sftp` | `orchardcore-ai-mcp-resources` |
| Give tools to AI agents in the user's browser (`document.modelContext`), and let the AI chat use the open page's tools | `CrestApps.OrchardCore.AI.WebMcp` | `orchardcore-ai-webmcp` |

All MCP features depend on `CrestApps.OrchardCore.AI`. The client feature also depends on `CrestApps.OrchardCore.Resources`, and the stdio and resource features depend on the client and server features respectively. Install the packages in the web/startup project.

## Guidelines

- Client and server are independent. Enable only the side you need.
- The server exposes **no tools by default**. Opt tools and tool instances in on the **Exposed tools** card of **Settings > Artificial intelligence**, or with `McpServerOptions.Tools` / `ExposeAllTools`. Prompts and resources are opt-in too.
- The client offers a remote server's tools only after an administrator accepts them on the connection's **Tools** page.
- Use `OpenId` authentication for the server in production; `None` is for local development only.
- Credentials on client connections and FTP/SFTP resources are encrypted at rest and blanked in deployment exports. With `OrchardCore.Secrets` on, use an Orchard Core secret instead: exports then carry only its name.
- Every tool of the server declares who may call it, checked for the user the client signs in as. A client with the server's API key is a visitor unless a role is chosen for the key, and one without authentication is a visitor. MCP connections, prompts and resources have a **Who may use it** card for the same purpose (see `orchardcore-ai-tools`).

## Admin screens

Under **Artificial intelligence > Model context protocol**:

| Screen | Feature | Permission |
|---|---|---|
| **MCP hosts** | MCP Client | `ManageMcpConnections` |
| **Prompts** | MCP Server | `ManageMcpPrompts` |
| **Resources** | MCP Server | `ManageMcpResources` |

The MCP server fields of **Settings > Artificial intelligence** (its section of the **Authentication** card, the **Exposed tools**, **Exposed prompts and resources** and **Hosts and origins** cards) need `ManageMcpServerSettings`. Calling the server in `OpenId` mode needs `AccessMcpServer` when `RequireAccessPermission` is `true`. All three lists render through Orchard Core's `AdminList` shape (`McpConnections`, `McpPrompts`, `McpResources`); see `orchardcore-admin-lists`.

## Recipe and deployment steps

| Step | Root array | Notes |
|---|---|---|
| `McpConnection` | `Connections` | `Source` (`sse` or `stdio`) is required for a new connection |
| `McpPrompt` | `Prompts` | `Prompt.Name` is the key; messages use role `user` or `assistant` |
| `McpResource` | `Resources` | `Source` is the resource type; `Resource.Uri` may be the path portion |

With `OrchardCore.Deployment` enabled, the **MCP connections**, **MCP prompts** and **MCP resources** deployment steps appear under **Artificial intelligence** in the deployment-plan editor and export in the same shape the recipe steps import (secrets blanked). With **CrestApps Recipes** (`CrestApps.OrchardCore.Recipes`) enabled, all three recipe steps have JSON schemas, so the JSON import editor and the `recipe-step-schema` MCP resource validate them.

## Combined setup

Connect to a remote MCP server and expose Orchard Core's own content search to MCP clients:

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.AI",
        "CrestApps.OrchardCore.AI.Agent",
        "CrestApps.OrchardCore.AI.Mcp",
        "CrestApps.OrchardCore.AI.Mcp.Server"
      ],
      "disable": []
    },
    {
      "name": "McpConnection",
      "Connections": [
        {
          "Source": "sse",
          "DisplayText": "Remote tools server",
          "Properties": {
            "SseMcpConnectionMetadata": {
              "Endpoint": "https://mcp-tools.example.com/",
              "AuthenticationType": "Anonymous"
            }
          }
        }
      ]
    }
  ]
}
```

After the import, open the connection's **Tools** page and accept its tools. Then allow the tools for MCP clients in `appsettings.json` (or on the **Exposed tools** card). Exposing a tool doesn't let a client call it: `searchForContentItems` needs `EditContent` and `getContentItemById` needs permission to view the item, so give the client's user or OpenID application a role with those permissions:

```json
{
  "OrchardCore": {
    "CrestApps": {
      "AI": {
        "McpServer": {
          "AuthenticationType": "OpenId",
          "RequireAccessPermission": true,
          "Tools": [ "searchForContentItems", "getContentItemById" ]
        }
      }
    }
  }
}
```

An AI provider connection and a chat deployment are also needed before profiles can use the remote tools; see `orchardcore-ai-connections` and `orchardcore-ai-providers`. More end-to-end samples are in [references/ai-mcp-examples.md](references/ai-mcp-examples.md).

## Upgrading from 2.x

- The MCP Server no longer exposes every tool, prompt and resource. Opt them in after upgrading.
- MCP connections offer no tools until you accept them on each connection's **Tools** page.
- `McpServerOptions` is refreshed live through `IOptionsMonitor<T>`; code reading it through `IOptions<T>` must switch.
- The MCP lists use Orchard Core's `AdminList` shape; whole-row template overrides only apply to the List layout.

## Discover MCP servers

- [Docker Hub MCP images](https://hub.docker.com/search?q=mcp)
- [MCP.so](https://mcp.so/)
- [Glama.ai MCP servers](https://glama.ai/mcp/servers)
- [MCPServers.org](https://mcpservers.org/)
