---
name: crestapps-core-mcp
description: Skill for CrestApps.Core Model Context Protocol support in any ASP.NET Core host. Covers AddMcpClient and AddCoreAIMcpClient with SSE and StdIO transports, the OAuth2 token service with IOAuth2MtlsHandlerFactory, McpConnection stores and custom IMcpClientTransportProvider, AddMcpServer with the MCP C# SDK, WithCrestAppsHandlers, MapMcp and McpServerOptions authentication, who may call a connection's tools with McpConnectionAccessMetadata, accepting pinned remote tools with IMcpToolPinService, mcp_invoke, opt-in exposure of tools, agents, prompts and resources, McpOriginCheck, rich tool results through McpToolResultMapper, IAIToolContentProvider and IMcpToolContentProvider, catalog prompts and resources, custom resource types with AddCoreAIMcpResourceType and McpResourceTypeHandlerBase, knowledge figure resources, and upgrading 1.x MCP hosts.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps.Core MCP

`CrestApps.Core.AI.Mcp` provides both sides of MCP: a client that turns remote MCP servers into orchestrator tools, and server handlers that expose CrestApps tools, tool instances, agents, prompts and resources through the official MCP C# SDK. FTP and SFTP resource types are covered in `crestapps-core-mcp-file-resources`; giving tools to AI agents in the browser through `document.modelContext` is covered in `crestapps-core-webmcp`.

## Client

```csharp
builder.Services.AddCrestAppsCore(crestApps => crestApps
    .AddAISuite(ai => ai
        .AddOpenAI()
        .AddMcpClient(mcpClient => mcpClient
            .AddEntityCoreStores()))   // or .AddYesSqlStores(); registers the McpConnection catalog
    .AddEntityCoreSqliteDataStore("Data Source=app.db"));
```

- `AddCoreAIMcpClient(includeStdIoTransport: true)` registers `McpService`, `IOAuth2TokenService`, metadata caching, `IMcpCapabilityResolver`, `McpToolRegistryProvider`, `McpAICompletionContextBuilderHandler` and the `sse` and `stdIo` transports. Pass `false`, or call `AddCoreAIMcpServices()` plus `AddCoreAISseMcpClientTransport()`, to leave out the local-process transport.
- An `McpConnection.Source` names the transport. Settings live in `SseMcpConnectionMetadata` or `StdioMcpConnectionMetadata` on its `Properties`; secrets are protected with Data Protection.
- Profiles select connections through `AIProfileMcpMetadata.ConnectionIds`. Tools appear as `mcp:{connectionId}:{toolName}` entries.
- Create, update and delete connections through `ISourceCatalogManager<McpConnection>`, not `ICatalog<McpConnection>`, so handlers check the access rule and clear the cached listing.
- Credentials are read through `ICredentialReader`, so a host can supply them from a secret store (see `crestapps-core-foundations`).
- **Two things must be done before a connection offers any tool**: give it an access rule (or map the default permission) and accept its tools.
- Add a transport by registering an `IMcpClientTransportProvider` and `McpClientAIOptions.AddTransportType(...)`.

### Who May Call a Connection's Tools

```csharp
using CrestApps.Core.AI.Mcp.Models;
using CrestApps.Core.AI.Tooling;

connection.Put(new McpConnectionAccessMetadata
{
    Callers = AIToolCallers.SignedInUsers,
    Kind = AIToolKind.Read,
    Tools =
    {
        ["delete_page"] = new AIToolConnectionAccessSettings
        {
            Callers = AIToolCallers.Permissions,
            Permissions = ["ManagePages"],
            Kind = AIToolKind.Destructive,
        },
    },
});
```

- A connection saved without it needs its default permission, is `External` and asks for an approval on every call.
- `Tools` overrides the connection per remote tool name. An override replaces the connection's callers and kind, so it can open a tool **wider** than the connection. `RequiresApproval` on either is an approval floor no profile policy lifts.
- A `Destructive` or `Security` remote tool is never open to visitors.
- The connection's own rule also decides who may read its prompts and resources. A server is not contacted for a caller who may not use its connection.
- Remote tools run with the connection's stored credentials for every caller, so this rule is the only control over who uses them. Calls are checked against the current rule and pins.

### Accept a Connection's Tools

A connection offers no tool until an administrator accepts it, and a tool whose name, description or input schema changes is hidden until accepted again. `McpConnectionToolPins` on the connection keeps a hash per tool. The framework has no review page: a host shows one, or seeds the pins through an import.

```csharp
using CrestApps.Core.AI.Mcp;

// Show the rows: state, checkbox value, and why a tool would not be offered.
var review = pinService.GetReview(connection, capabilities);

// On post, accept the checkboxes the administrator ticked.
var outcome = await pinService.AcceptReviewedAsync(connection, capabilities, selections, cancellationToken);
```

`pinService` is `IMcpToolPinService`. `RevokeReviewedAsync` revokes; `GetChanges`, `AcceptChangesAsync`, `AcceptToolsAsync` and `RevokeToolsAsync` are the lower-level calls. Changing the connection's server (scheme, host, port, or the StdIO command, arguments, folder or environment) removes the accepted tools; an editor that changes the record without passing data removes `McpConnectionToolPins` itself when `McpServerAddress.IsSameServer` or `StdioMcpConnectionMetadata.StartsSameProgram` returns `false`.

A remote tool is also left out, with a warning, when:

- its name does not match `^[a-zA-Z0-9_-]{1,64}$`, or is the name of a tool, alias, tool instance or agent of the application;
- two connections offer the same name (an MCP tool wins over an A2A skill);
- its schema hides characters in what a call must match (`RemoteToolText.HasHiddenContractText`);
- the server lists more than 1,000 tools (then none is offered).

Remote names and descriptions are cleaned of hidden characters and cut (1,024 characters for a description), and prompts mark them as untrusted.

### mcp_invoke

The system tool `mcp_invoke` calls tools, prompts and resources of the connections the request selected (`AICompletionContext.McpConnectionIds` and `McpToolNames`), and is offered only when there is one. It follows the same rules and pins. It cannot ask for an approval, so it runs an approval tool only when the profile's policy runs that kind without asking.

### Connections and Transport

- SSE requests go through the named `HttpClient` `McpConstants.HttpClientName` (`"CrestApps.Mcp"`). They stay on the scheme, host and port of the endpoint: a redirect elsewhere, or from HTTP to HTTPS, is refused, so store the final address.
- `McpService.GetOrCreateClientAsync(connection)` opens a new client each time. The caller disposes it: `await using var client = await mcpService.GetOrCreateClientAsync(connection);`.

### OAuth2 Token Service

`AddCoreAIOAuth2TokenService()` (called by `AddCoreAIServices()` and `AddCoreAIMcpServices()`) registers `IOAuth2TokenService` (`DefaultOAuth2TokenService`, tokens cached in `IMemoryCache` per credential), the named `HttpClient` `DefaultOAuth2TokenService.HttpClientName` (`"DefaultOAuth2TokenService"`) and `IOAuth2MtlsHandlerFactory` (`DefaultOAuth2MtlsHandlerFactory`). A host that registers `DefaultOAuth2TokenService` itself calls `AddCoreAIOAuth2TokenService()` instead.

- Token requests never follow redirects, because the form carries the client secret or assertion. A token endpoint that redirects (to `https`, to add a trailing slash) fails and the error log names the target; configure that address as the token endpoint.
- The client credentials and private key JWT grants use the named client. A `SocketsHttpHandler` or `HttpClientHandler` set as its primary handler (also inside a `DelegatingHandler`, before or after registration) is kept with redirects turned off; any other handler is left as it is with a warning logged once.
- The mTLS grant gets a new handler per request from `IOAuth2MtlsHandlerFactory.CreateHandler(X509Certificate2)`, which the service disposes; `ConfigureHttpClientDefaults` does not reach it. Register your own factory to control where mTLS requests connect:

```csharp
using System.Security.Cryptography.X509Certificates;
using CrestApps.Core.AI.Services;

public sealed class GuardedOAuth2MtlsHandlerFactory : IOAuth2MtlsHandlerFactory
{
    public HttpMessageHandler CreateHandler(X509Certificate2 clientCertificate)
    {
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            SslOptions =
            {
                ClientCertificates = [clientCertificate],
                LocalCertificateSelectionCallback = (_, _, _, _, _) => clientCertificate,
            },
            ConnectCallback = AddressGuard.ConnectAsync,
        };
    }
}

builder.Services.AddSingleton<IOAuth2MtlsHandlerFactory, GuardedOAuth2MtlsHandlerFactory>();
```

`AddressGuard.ConnectAsync` stands for the host's own callback that resolves the host, refuses addresses it should not reach and opens the socket. `UseProxy = false` matters: through a proxy, `ConnectCallback` only sees the proxy's address. Code that constructs `DefaultOAuth2TokenService` passes an `IOAuth2MtlsHandlerFactory` as the second argument.

## Server

```csharp
using CrestApps.Core.AI.Mcp;
using CrestApps.Core.AI.Mcp.Knowledge;
using CrestApps.Core.AI.Mcp.Models;

builder.Services.AddCrestAppsCore(crestApps => crestApps
    .AddAISuite(ai => ai
        .AddOpenAI()
        .AddMcpServer(mcpServer => mcpServer
            .AddYesSqlStores()           // McpPrompt and McpResource catalogs
            .AddKnowledgeResources())));

builder.Services.Configure<McpServerOptions>(options =>
{
    options.AuthenticationType = McpServerAuthenticationType.ApiKey;
    options.ApiKey = builder.Configuration["Mcp:ServerApiKey"];
    options.Tools = ["crestapps-docs", "calculator"];
    options.Agents = ["researcher"];
});

builder.Services.AddMcpServer(options =>
{
    options.ServerInfo = new() { Name = "My MCP Server", Version = "1.0" };
})
.WithHttpTransport(options =>
{
    // The SDK default (Stateless) does not map GET and DELETE /mcp.
    options.SessionMode = HttpServerSessionMode.StatefulForInitializeClients;
})
.WithCrestAppsHandlers();

var app = builder.Build();

app.MapMcp("mcp").RequireMcpOriginCheck();
```

- The first `AddMcpServer(...)` is the CrestApps builder (`AddCoreAIMcpServer()` registers `IMcpServerPromptService` and `IMcpServerResourceService`). `builder.Services.AddMcpServer()`, `WithHttpTransport()` and `app.MapMcp(...)` come from the MCP SDK.
- `WithCrestAppsHandlers()` wires list and call handlers for tools, prompts, resources and resource templates. It refuses `PerSessionExecutionContext` and `EnableLegacySse` at startup, and **tools registered with the MCP SDK (`WithTools<T>()`) are not exposed**: register them with `AddCoreAITool<T>()`.
- The endpoint answers `POST /mcp` for JSON-RPC, `GET /mcp` for a session's server-to-client stream and `DELETE /mcp` to end a session. `HttpServerSessionMode` (`ModelContextProtocol.AspNetCore`) is `StatefulForInitializeClients` (clients using the `initialize` handshake get an `Mcp-Session-Id`; clients on the `2026-07-28` revision or later are served without a session; the sample hosts' default), `Stateful` or `Stateless` (no `GET`/`DELETE`, answered `405`). Sessions live in process memory, so several nodes need session affinity or `Stateless`. The sample hosts read the mode from `CrestApps:AI:McpServer:SessionMode`.
- `McpServerOptions` is read through `IOptionsMonitor`, so hosts that back it with site settings change exposure without a redeploy.
- `McpServerOptions.AuthenticationType` is `OpenId` (default), `ApiKey` or `None` (development only), and `RequireAccessPermission` (default `true`) asks the host to require an access permission for OpenId callers. The API key lets a client in and grants no tools: such a client is a visitor unless the host maps the key to a service identity (`GetKeyClientPrincipalAsync` with `AIServiceIdentityKind.McpKey`, see `crestapps-core-tool-access`). These are settings, not middleware: the framework does not enforce them on `/mcp`. The sample hosts add a `UseWhen` branch for the endpoint path itself (`/mcp`, with or without a trailing slash, so admin pages under `/Mcp/...` keep the normal sign-in) that reads `IOptionsMonitor<McpServerOptions>`, compares the `Bearer` or `ApiKey` authorization header in fixed time for `ApiKey` mode, challenges anonymous users for `OpenId`, and checks a role when `RequireAccessPermission` is set. Apply equivalent authentication before exposing the endpoint.

### Origins and Hosts

A browser page may call the server only from an allowed origin, and the `Host` must be one the server answers to (loopback, `AllowedHosts`, or ASP.NET Core host filtering). A refused request is answered `403`:

```csharp
builder.Services.Configure<McpServerOptions>(options =>
{
    options.AllowedHosts = ["mcp.example.com"];
    options.AllowedOrigins = ["https://tools.example.com"];
});
```

Clients that send no `Origin` pass. Behind a TLS proxy, call `UseForwardedHeaders()` (proto and host) before the endpoints.

## What a Client May Call

Exposure is opt-in. Nothing is listed or callable until the settings allow it **and** the access gate offers it to the client of the request. `tools/list` and `tools/call` read one table, and a call resolves only the exact listed name.

| Option | Effect |
|---|---|
| `Tools` | allow-list of tool and tool instance names, case-insensitive, also matched by a tool's aliases; read even when `ExposeAllTools` is on. A tool that requires an approval is never exposed, even when named |
| `ExposeAllTools` | every **selectable** tool and tool instance except `Destructive` and `Security` tools and tools without a kind (name those in `Tools`), and tools that require an approval (never exposed); system and hidden tools are never exposed |
| `Agents` | allow-list of agent profile names |
| `ExposeAllAgents` | every agent profile (`AIProfileType.Agent`) that has a description, except system agents (`IsSystem`), which must be named in `Agents` |
| `Prompts`, `ExposeAllPrompts` | prompts, by name |
| `Resources`, `ExposeAllResources` | resources and templates, by name, URI or catalog id. An entry that is a catalog resource's id exposes only that resource, whatever name or URI another one has |

- An MCP client cannot approve a call, so a tool that requires an approval (`.RequireApproval()`, or a `Destructive`, `External` or `Security` kind) is exposed only when it opts out with `.RequireApproval(false)`.
- A catalog `McpPrompt` or `McpResource` also stores who may use it in `McpCapabilityAccessMetadata`; without it, it needs its default permission. Prompts and resources registered in code are served to authenticated clients only.
- A refused or failed call comes back as a result with `IsError = true`.
- Each tool is listed with the MCP annotations of its kind, every hint set explicitly: `Read` (`readOnlyHint`), `Write`, `Destructive` and `Security` (`destructiveHint` true for the last two), `External` (`openWorldHint`). A tool without a kind has no annotations.
- An agent is listed as one tool named after the agent, described by its description, taking a single `prompt`.
- Agents have their own switch so a host that already exposes tools does not start exposing agents on upgrade.
- An agent's internal tools, data sources and MCP connections are never filtered by `Tools` (the gate still limits them to what the client may use), and using them does not make them directly callable.
- An agent runs its own tools only when its profile sets `AgentMetadata.AllowToolInvocation = true`. Nested agent delegation stays suppressed. `AgentAvailability` is ignored for MCP.
- An agent's tools that require an approval do not run over MCP; the agent gets a "was not run" result, even when its profile runs them without asking (an MCP client is not a calling profile).
- A name shared with an exposed tool resolves to the tool, and the agent is skipped with a warning.
- The call handler opens an `AIInvocationScope` for each call, so agents run at top-level depth and citation tools register their references.

## Tool Results

`McpToolResultMapper` maps a tool result onto MCP content blocks: a `string` is one text block, an `IMcpToolContentProvider` returns its own `ContentBlock` list, and an `IAIToolContentProvider` (for example `DataSourceRetrievalResult` or `KnowledgeObjectToolResult`) is mapped from its `AIContent` list, so a search that found a figure returns text plus a resource link. In chat completions the same results reach the model as text.

## Custom Resource Types

```csharp
using CrestApps.Core.AI.Mcp;
using CrestApps.Core.AI.Mcp.Models;
using Microsoft.Extensions.Localization;
using ModelContextProtocol.Protocol;

// IProductCatalog is the host's own service.
public sealed class ProductSheetResourceHandler : McpResourceTypeHandlerBase
{
    public const string TypeName = "product-sheet";

    private readonly IProductCatalog _catalog;

    public ProductSheetResourceHandler(IProductCatalog catalog)
        : base(TypeName)
    {
        _catalog = catalog;
    }

    protected override async Task<ReadResourceResult> GetResultAsync(
        McpResource resource,
        IReadOnlyDictionary<string, string> variables,
        CancellationToken cancellationToken)
    {
        if (!variables.TryGetValue("sku", out var sku) || string.IsNullOrWhiteSpace(sku))
        {
            return CreateErrorResult(resource.Resource.Uri, "A product SKU is required.");
        }

        var markdown = await _catalog.GetSheetMarkdownAsync(sku, cancellationToken);

        return new ReadResourceResult
        {
            Contents =
            [
                new TextResourceContents
                {
                    Uri = resource.Resource.Uri,
                    MimeType = "text/markdown",
                    Text = markdown,
                },
            ],
        };
    }
}

builder.Services
    .AddCoreAIMcpServer()
    .AddCoreAIMcpResourceType<ProductSheetResourceHandler>(ProductSheetResourceHandler.TypeName, entry =>
    {
        entry.DisplayName = new LocalizedString("ProductSheet", "Product sheet");
        entry.Description = new LocalizedString("ProductSheet Description", "Reads a product data sheet by SKU.");
        entry.SupportedVariables = [new McpResourceVariable("sku")];
    });
```

Publish the records with `McpServerOptions.Resources` or `ExposeAllResources`, and give each a `McpCapabilityAccessMetadata`.

- `AddCoreAIMcpResourceType<THandler>(type, configure)` adds an `McpResourceTypeEntry` to `McpOptions`, registers the handler scoped, as `IMcpResourceTypeHandler`, and keyed by `type`. Some docs call it `AddMcpResourceType`; that method does not exist.
- A stored `McpResource` with `Source = "product-sheet"` and a URI template such as `product-sheet://catalog/{sku}` is published as a resource template; a fixed URI is published as a resource. `McpResourceUri.TryMatch` extracts the variables, and the last variable may span path segments.
- Use `SanitizePath(...)` from the base class for path variables, and `IMcpResourceHandler.Exporting` to strip secrets from exported resources.
- `AddKnowledgeResources()` (`CrestApps.Core.AI.Mcp.Knowledge`, type `datasource-figure`) publishes `crestapps://datasource/{dataSourceId}/figure/{figureId}` and serves only figures and charts that belong to that data source. `IMcpDataSourceReadAuthorizer` decides who may read a data source; the default allows only those listed in `McpDataSourceFigureOptions` (`DataSourceIds` or `AllowAllDataSources`).

## Upgrading Within 2.0 Previews

- **MCP connections offer no tools until an administrator accepts them**, including connections saved before. Add a review page or seed `McpConnectionToolPins`.
- **Connections without `McpConnectionAccessMetadata`** need the default permission, are `External` and need an approval.
- Prompts and resources are no longer exposed by default. Set `ExposeAllPrompts`/`Prompts` and `ExposeAllResources`/`Resources`.
- A tool that requires an approval is never exposed, named or not. `ExposeAllTools` also leaves out tools without a kind.
- API-key clients are visitors unless mapped to a service identity.
- A deployed server a browser calls from its own origin needs its host in `AllowedHosts`.
- `mcp_invoke` reaches only the request's selected connections.
- Configure the MCP connection `HttpClient` under its new name, `CrestApps.Mcp`.
- ModelContextProtocol 2.x defaults the Streamable HTTP transport to `Stateless`, which answers `GET` and `DELETE /mcp` with `405`; set `HttpServerTransportOptions.SessionMode`.
- OAuth2 token requests no longer follow redirects; mTLS requests use `IOAuth2MtlsHandlerFactory`.

## Upgrading from 1.x

- Add `Agents` or `ExposeAllAgents` to expose agents; existing `Tools` and `ExposeAllTools` settings never expose agents.
- Tool results are no longer flattened to text over MCP. Implement `IAIToolContentProvider` or `IMcpToolContentProvider` on rich results.
- `CrestApps.Core.AI.Mcp.Ftp` and `CrestApps.Core.AI.Mcp.Sftp` are replaced by `CrestApps.Core.AI.Ftp` and `CrestApps.Core.AI.Sftp`; see `crestapps-core-mcp-file-resources`.
- The pinned MCP SDK moved from 2.0.0 to 2.4.0.
