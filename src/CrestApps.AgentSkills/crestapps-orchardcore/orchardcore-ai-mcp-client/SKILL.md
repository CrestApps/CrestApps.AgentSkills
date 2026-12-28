---
name: orchardcore-ai-mcp-client
description: Skill for connecting Orchard Core to external MCP servers with the CrestApps MCP client features CrestApps.OrchardCore.AI.Mcp (remote SSE and HTTP transport) and CrestApps.OrchardCore.AI.Mcp.Stdio (local process transport). Covers the MCP Hosts admin screen, SseMcpConnectionMetadata authentication types (Anonymous, ApiKey, Basic, OAuth2ClientCredentials, OAuth2PrivateKeyJwt, OAuth2Mtls, CustomHeaders), StdioMcpConnectionMetadata, the McpConnection recipe step with its required Source value, accepting a connection's tools on its Tools page (McpConnectionToolPins), who may use them (McpConnectionAccessMetadata), deployment export with secrets cleared, the ManageMcpConnections permission, and assigning MCP connections to AI profiles, profile templates, chat interactions and the AI Completion using Direct Config workflow task. Use this skill when requests mention Orchard Core MCP client, MCP connections, MCP Hosts, running an MCP server in Docker, or MCP tools that are not offered.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core MCP Client

The MCP client features let AI profiles, chat interactions, and workflow tasks call tools, prompts, and resources hosted by external MCP servers.

## Guidelines

- `CrestApps.OrchardCore.AI.Mcp` adds the client runtime and the remote **Server-Sent Events** transport (source `sse`). It depends on `CrestApps.OrchardCore.AI` and `CrestApps.OrchardCore.Resources`.
- `CrestApps.OrchardCore.AI.Mcp.Stdio` adds the local process transport (source `stdIo`, matched case-insensitively). Enable it only on hosts that may start local processes.
- Install `CrestApps.OrchardCore.AI.Mcp` in the web/startup project.
- Connections are managed under **Artificial intelligence > Model context protocol > MCP hosts** (permission `ManageMcpConnections`).
- **A connection offers no tools until an administrator accepts them** on its **Tools** page, and each caller must pass its **Who may use it** rule.
- Credentials are encrypted at rest with ASP.NET Core Data Protection and cleared from deployment exports. Never commit plaintext secrets in recipes.

## Enable the features

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.AI",
        "CrestApps.OrchardCore.AI.Mcp",
        "CrestApps.OrchardCore.AI.Mcp.Stdio"
      ],
      "disable": []
    }
  ]
}
```

Drop `CrestApps.OrchardCore.AI.Mcp.Stdio` when you only connect to remote servers.

## Add a remote connection

1. Open **Artificial intelligence > Model context protocol > MCP hosts**.
2. Click **Add connection** and choose **Server-Sent Events**.
3. Enter a **Title**, the server **Endpoint** (for example `https://mcp.example.com/`), and an **Authentication** method.
4. Save.

### Authentication types (`SseMcpConnectionMetadata.AuthenticationType`)

| Value | Fields |
|---|---|
| `Anonymous` | None |
| `ApiKey` | `ApiKey`, `ApiKeyHeaderName` (default `Authorization`), optional `ApiKeyPrefix` such as `Bearer` |
| `Basic` | `BasicUsername`, `BasicPassword` |
| `OAuth2ClientCredentials` | `OAuth2TokenEndpoint`, `OAuth2ClientId`, `OAuth2ClientSecret`, `OAuth2Scopes` |
| `OAuth2PrivateKeyJwt` | `OAuth2TokenEndpoint`, `OAuth2ClientId`, `OAuth2PrivateKey` (PEM), optional `OAuth2KeyId`, `OAuth2Scopes` |
| `OAuth2Mtls` | `OAuth2TokenEndpoint`, `OAuth2ClientId`, `OAuth2ClientCertificate` (Base64 PFX), optional `OAuth2ClientCertificatePassword`, `OAuth2Scopes` |
| `CustomHeaders` | `AdditionalHeaders` as a JSON object |

OAuth tokens are acquired with the client credentials grant and cached. The editor shares **Token endpoint**, **Client ID**, and **Scopes** across the OAuth variants.

Only HTTP and HTTPS endpoints are accepted, and redirects to another server are not followed. A stored credential is sent only to the server it was entered for: when the scheme, host or port of the endpoint (or of the token endpoint, for OAuth) changes, enter it again and review the tools again. Another path on the same server keeps it. Keeping the same Orchard Core secret for another server needs **View secrets**.

## Accept the tools

A remote server can add a tool or change one at any time, so the AI is offered a tool only while the server lists it exactly as an administrator accepted it. Creating a connection opens its **Tools** page (also the **Tools** button on the list; permission `ManageMcpConnections`):

| State | Meaning |
|---|---|
| **New** | Never accepted. Not offered |
| **Changed** | Its description or input differs from what was accepted. Not offered until accepted again |
| **Removed** | Accepted, but the server no longer lists it |
| **Unknown** | The server did not answer. Accepted tools stay accepted |
| **Will not be offered** | Its schema hides characters a person can't see, or the server lists more than 1,000 tools |

Read the description and **Full input schema** before you **Accept**: they can carry instructions to the AI. **Revoke** stops offering a tool. The accepted tools are stored in `Properties.McpConnectionToolPins`, which recipes and deployments carry. Moving the connection to another server, or changing a local server's command, arguments, folder or environment, drops them.

## Who may use the tools

The **Who may use it** card decides who is offered the accepted tools and who may call them:

- By default, the holders of `AccessMcpConnection_{connectionId}` (implied by **Access the tools of any MCP connection**).
- The kind is External by default, so a person approves each call. A tool that only reads can get its own rule on the **Rules of single tools** card, so it runs without asking, also from a workflow or voice call.

```json
"Properties": {
  "McpConnectionAccessMetadata": {
    "Callers": "Permissions",
    "Permissions": [ "ManageGitHubIssues" ],
    "Kind": "External",
    "Tools": {
      "search_issues": { "Callers": "SignedInUsers", "Kind": "Read" }
    }
  }
}
```

A tool's own rule replaces the connection's callers for that tool. See "Tools configured as data" in `orchardcore-ai-tools`.

## Add a local (stdio) connection

1. Install Docker and pull an MCP image, for example `mcp/time`.
2. Open **MCP hosts**, click **Add connection**, and choose **Standard input/output**.
3. Enter a **Title**, the **Command** `docker`, and **Command arguments** `["run", "-i", "--rm", "mcp/time"]`.
4. Save.

`StdioMcpConnectionMetadata` also supports `WorkingDirectory` and `EnvironmentVariables`.

## Recipe step

The `McpConnection` step creates or updates connections. `Source` is required for a new connection (`sse` or `stdio`); without it the import reports "Could not find provider name". An entry whose `ItemId` matches an existing connection is updated.

```json
{
  "steps": [
    {
      "name": "McpConnection",
      "Connections": [
        {
          "Source": "sse",
          "DisplayText": "Remote tools server",
          "Properties": {
            "SseMcpConnectionMetadata": {
              "Endpoint": "https://mcp.example.com/",
              "AuthenticationType": "ApiKey",
              "ApiKeyHeaderName": "Authorization",
              "ApiKeyPrefix": "Bearer",
              "ApiKey": "{{McpToolsApiKey}}"
            }
          }
        },
        {
          "Source": "stdio",
          "DisplayText": "Global time capabilities",
          "Properties": {
            "StdioMcpConnectionMetadata": {
              "Command": "docker",
              "Arguments": [ "run", "-i", "--rm", "mcp/time" ]
            }
          }
        }
      ]
    }
  ]
}
```

Sensitive values supplied in a recipe (`ApiKey`, `BasicPassword`, `OAuth2ClientSecret`, `OAuth2PrivateKey`, `OAuth2ClientCertificate`, `OAuth2ClientCertificatePassword`) are encrypted on import. Do not paste already-encrypted values. Better, keep them in Orchard Core secrets and send only their names: `"SecretReferences": { "Names": { "ApiKey": "McpConnection.ApiKey" } }` in `Properties` (see `orchardcore-credentials-and-secrets`). A PEM private key can't use a secret.

With `OrchardCore.Deployment` enabled, the **MCP connections** deployment step exports all or selected connections, with those secret fields blanked, and only the names of custom headers and environment variables. Re-enter the values on the target tenant. An imported update that leaves a credential out keeps the stored one while the server stays the same; one that moves the server without it removes the stored one and reports an error when the sign-in needs it. With **CrestApps Recipes** (`CrestApps.OrchardCore.Recipes`) enabled, the `McpConnection` step has a JSON schema.

## Assign connections

After a connection exists, select it where the model should use it:

| Surface | Where |
|---|---|
| AI Profile | **Capabilities** tab, **MCP connections** |
| AI Profile Template (Profile source) | **Capabilities** tab |
| Chat Interaction | **Capabilities** tab, **Connections** |
| AI Completion using Direct Config workflow task | **Capabilities** tab (needs `CrestApps.OrchardCore.AI.Chat.Interactions` and `OrchardCore.Workflows`) |

The selector renders only when at least one connection exists.

## Admin list

**MCP hosts** uses Orchard Core's `AdminList` shape (list name `McpConnections`), so it follows the site's List or Grid layout. See `orchardcore-admin-lists` for columns and layout overrides.

## Upgrading from 2.x

- Existing connections have no accepted tools, so they offer none after the upgrade. Open each connection's **Tools** page and accept the tools it should offer, then check its **Who may use it** card.
- Older samples of the `McpConnection` step omitted `Source`, which the step has always required for new connections; add it.
- Theme overrides of the old connection list rows only apply to the List layout; see `orchardcore-admin-lists`.

## Troubleshooting

| Symptom | Check |
|---|---|
| Recipe reports "Could not find provider name" | Add `"Source": "sse"` or `"Source": "stdio"`. |
| "Invalid source used for MCP connection" | The stdio feature is not enabled, or the source name is misspelled. |
| Stdio connection never starts | The command is not on the server PATH, or the host blocks process creation. |
| Remote tools never appear in chat | No tool is accepted on the connection's **Tools** page, the caller doesn't pass its **Who may use it** rule, the connection is not selected on the profile or interaction, or the remote server rejects the credentials. |
| Imported connection fails to authenticate | Secrets are blanked in exports; re-enter them. |
| A tool stopped being offered | The server changed it. Review it as **Changed** on the **Tools** page. |
| A tool never runs from a workflow or voice call | It asks for approval. Give it a **Read** rule without approval if it only reads. |

See `orchardcore-ai-mcp-server` to expose Orchard Core itself as an MCP server, and `orchardcore-ai-webmcp` to give tools to AI agents in the user's browser.
