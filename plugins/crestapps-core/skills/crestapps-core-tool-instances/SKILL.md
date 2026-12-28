---
name: crestapps-core-tool-instances
description: Skill for user-configured AI tool instances in CrestApps.Core 2.0. Covers AddToolInstances with YesSql or EntityCore stores, authoring an IAIToolInstanceSource and registering it with AddSource, AIToolInstance names, descriptions and the tool_instance_ function prefix, attaching instances with AIToolInstanceMetadata, declared parameters with AIToolInstanceParameterCapabilities, AIToolParameterBindingOption, Model, Fixed and Context fills, AIToolParameterBinder, AIToolParameterSchemaBuilder and IAIToolParameterContextResolver, the HTTP API request source with OAuth 2.0 tokens bound to their addresses, documentation search sources with DocumentationSearchOptions and its UserAgent, the data source search source, who may call an instance with AIToolInstanceAccessMetadata, and what a source requires with AIToolInstanceSourceAccess. Use it when letting users configure callable tools, exposing several knowledge bases or documentation sites to the model, or limiting an instance to some users.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps.Core Tool Instances

A developer writes a **source** (`IAIToolInstanceSource`) once; users create many **instances** (`AIToolInstance`) of it, each with its own name, description and settings. Every instance reaches the model as a distinct function, so the model only decides when to call it.

## Guidelines

- `AddToolInstances(...)` registers the catalog manager, the completion handler and the default `IAIToolParameterContextResolver`; with `useDefaultRegistry: true` (default) it also registers `ToolInstanceRegistryProvider`.
- Register a store on the tool-instances builder (`AddYesSqlStores()` or `AddEntityCoreStores()`); the feature does not pick one. YesSql hosts create the table with `schemaBuilder.CreateAIToolInstanceIndexSchemaAsync(yesSqlStoreOptions)`.
- An instance's `Name` is its stable lookup key and is fixed after creation. Its function name is `instance.GetFunctionName()`: `tool_instance_` plus a provider-safe version of the name, capped at 64 characters, with a deterministic hash when normalization is lossy, so it never collides with an `AddCoreAITool` name.
- Write a specific `Description`; it is the model's main signal for choosing between instances.
- Every instance needs an access rule that lets its callers in. One saved without a rule needs the application's default permission, which nobody holds until `AIToolPermissionOptions.DefaultPolicyName` is set (see [Who May Call an Instance](#who-may-call-an-instance)).
- Declare `entry.Access` on your source, or its instances are `Write` and can't be opened to anyone.
- Protect secrets in settings with ASP.NET Core Data Protection and never expose them as model arguments. Use `Fixed` or `Context` parameter fills for values the model must not choose.

## Registration

```csharp
builder.Services.AddCrestAppsCore(crestApps => crestApps
    .AddAISuite(ai => ai
        .AddYesSqlStores()
        .AddToolInstances(toolInstances => toolInstances
            .AddYesSqlStores()
            .AddHttpApiRequestSource()
            .AddDocumentationSearchSources()
            .AddDataSourceSearchSource()
            .AddSource<OrderStatusToolInstanceSource>("order-status", entry =>
            {
                entry.DisplayName = new LocalizedString("order-status", "Order status");
                entry.Description = new LocalizedString("order-status", "Looks up orders in a configured order system.");
                entry.Category = new LocalizedString("Integrations", "Integrations");
                entry.Access = new AIToolInstanceSourceAccess
                {
                    MinimumKind = AIToolKind.Read,
                    AllowsAnyone = true,
                };
            }))));
```

`AddSource<TSource>(name, configure)` registers a keyed scoped `IAIToolInstanceSource` under `name` (the value stored in each instance's `Source`) and records `AIToolInstanceSourceEntry` metadata (`DisplayName`, `Description`, `Category`, `Parameters`, `Access`). An empty display name defaults to the source name.

## Implement a Source

```csharp
using CrestApps.Core;
using CrestApps.Core.AI.Tooling;
using Microsoft.Extensions.AI;

public sealed class OrderStatusToolInstanceSource : IAIToolInstanceSource
{
    public AITool CreateTool(AIToolInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);

        var settings = instance.TryGet<OrderStatusToolSettings>(out var stored)
            ? stored
            : new OrderStatusToolSettings();

        var functionName = instance.GetFunctionName();
        var description = string.IsNullOrWhiteSpace(instance.Description) ? functionName : instance.Description;

        return new OrderStatusToolFunction(functionName, description, settings, instance);
    }
}

public sealed class OrderStatusToolSettings
{
    public string BaseUrl { get; set; }

    public string ProtectedApiKey { get; set; }
}
```

`OrderStatusToolFunction` is the application's `AIFunction`; a full parameter-aware version is in [tool-instance-parameters-examples.md](references/tool-instance-parameters-examples.md). Save settings with `instance.Put(new OrderStatusToolSettings { ... })`.

## Attach Instances

```csharp
profile.Alter<AIToolInstanceMetadata>(metadata =>
{
    metadata.ToolInstanceNames = ["orders-eu", "weather-api"];
});
```

The same works on a `ChatInteraction`. `AIToolInstanceCompletionContextBuilderHandler` copies the names onto `AICompletionContext.ToolInstanceNames`, and the registry provider materializes each one, so every orchestrator honors them.

## Parameters

Parameters let whoever configures an instance declare typed, described arguments instead of an untyped bag. Each parameter (`AIToolInstanceParameter`) has a `Name`, `Description`, `Type` (`String`, `Integer`, `Number`, `Boolean`), `Required`, `DefaultValue`, `AllowedValues`, `IsSecret`, a **fill** and a **binding**:

| `AIToolParameterFill` | In the schema | Value from |
|---|---|---|
| `Model` | Yes | The model, or the default when omitted |
| `Fixed` | No | A value pinned on the instance |
| `Context` | No | An `IAIToolParameterContextResolver` key such as `user.id`, `user.name`, `user.email`, `resource.id`, `now.utc` |

Parameter support is opt-in per source. A source advertises what it can honor with `AIToolInstanceSourceEntry.Parameters`; a source without capabilities hides the editor and rejects saved parameters, so a parameter can never be shown to the model and then dropped.

```csharp
.AddSource<OrderStatusToolInstanceSource>("order-status", entry =>
{
    entry.DisplayName = new LocalizedString("order-status", "Order status");
    entry.Parameters = new AIToolInstanceParameterCapabilities
    {
        ReservedNames = ["query"],
        Bindings =
        [
            new AIToolParameterBindingOption("Argument")
            {
                DisplayName = new LocalizedString("Argument", "Call argument"),
            },
            new AIToolParameterBindingOption("Header")
            {
                DisplayName = new LocalizedString("Header", "Request header"),
                AllowedFills = [AIToolParameterFill.Fixed, AIToolParameterFill.Context],
            },
        ],
    };
});
```

Then consume them in the function: `AIToolParameterBinder.GetParameters(instance)`, `AIToolParameterSchemaBuilder.Merge(baseSchema, parameters)` for the schema (only model-filled parameters appear), and `AIToolParameterBinder.Resolve(parameters, arguments, services, unprotect)` at invocation, which applies precedence, coercion, allowed values and defaults and returns errors to report to the model. Declaring without consuming silently drops values; test both halves.

Register an `IAIToolParameterContextResolver` (`SupportedKeys` plus `TryResolve(contextKey, services, out value)`) to add context keys; resolvers are tried in registration order.

## Built-in Sources

`AddHttpApiRequestSource()` instances are `External` (`Destructive` for `DELETE`), so each call needs an approval and they do not run where nobody can be asked; pass `entry => entry.Access.AllowsAnyone = true` to let instances be opened to anyone. The search sources are `Read` and may be opened to anyone.

| Registration | Source name | What an instance does |
|---|---|---|
| `AddHttpApiRequestSource()` | `http-api-request` | Calls one HTTP API with stored auth (`None`, `ApiKey`, `Bearer`, `Basic`, `OAuth2` with cached tokens), headers, `PathTemplate` and parameter bindings `Query:<key>`, `Path`, `Body:<dotted.path>`, `Header:<name>` (model fills refused for headers) |
| `AddSitemapDocumentationSource()` | `sitemap-documentation` | Crawls a site's sitemap (index, gzip, RSS/Atom, text, `robots.txt` discovery) and ranks pages locally |
| `AddSearchIndexDocumentationSource()` | `search-index-documentation` | Downloads a prebuilt JSON search index and ranks it locally |
| `AddAlgoliaDocumentationSource()` | `algolia-documentation` | Queries Algolia DocSearch |
| `AddWebsiteSearchSource()` | `website-search` | Queries a site's own search API live (WordPress REST by default; paths overridable) |
| `AddDataSourceSearchSource()` | `data-source-search` | Vector search over one AI data source |

### HTTP API Addresses

Every request carries the instance's credential, so it goes only to the configured address and below it:

- A path from the model must stay below `BaseUrl` and `PathTemplate`. A `..`, however it is escaped, is refused before anything is sent, and the value of a `Path` parameter can't hold a `.` or `..` segment.
- A configured query parameter keeps its value. A query in the model's path counts as the free-form `query` argument: it is refused when `AllowModelProvidedQuery` is off or a parameter is bound to `Query`. The model can't repeat a parameter that is in the query of `BaseUrl` or `PathTemplate`. Its path goes before that query: `https://api.example.com/v1?tenant=1` with the path `orders` calls `/v1/orders?tenant=1`.
- Redirects are not followed, for the API or the token endpoint, not even on the same server; the model gets the status and an explanation. Configure the final address (HTTPS, trailing slash).
- Cookies are not kept. A primary handler you set for the `HttpApiRequestToolConstants.HttpClientName` client is kept, with redirects and cookies turned off.

### HTTP API OAuth 2.0 Tokens

With `AuthenticationType = OAuth2`, the tool caches its tokens on the instance as `HttpApiRequestTokenState` (access and refresh tokens data-protected with `HttpApiRequestToolConstants.DataProtectionPurpose`, token type, expiry, plus the `BaseUrl` and `TokenEndpoint` they were issued for):

- A cached state is used only when its `BaseUrl` and `TokenEndpoint` match the instance's current settings, so an access token never goes to another host and a refresh token is never posted to another endpoint. A state saved by an older version has no addresses and is ignored once (a new token is requested).
- A new token is requested with `refresh_token`, else `password` when `Username` is set, else `client_credentials`. When every token request fails, the call goes out without a token; an expired cached token is never sent.
- Before saving, the tool re-reads the stored instance and saves nothing when it was deleted or a token-relevant setting (`AuthenticationType`, `BaseUrl`, `TokenEndpoint`, `ClientId`, `ClientSecret`, `Username`, `Password`, `Scope`) changed during the call (or a secret an `ICredentialReader` supplies did); otherwise the state is written onto the stored copy, keeping concurrent edits.
- Secrets are read through `ICredentialReader` (see `crestapps-core-foundations`), as the Algolia source's API key is. When a user picks another secret that leaves the settings unchanged, drop the cached token with `instance.Remove<HttpApiRequestTokenState>()`.
- Response bodies are read through `BoundedHttpContent` and cut to 16,000 characters, so the tool never buffers more than it returns.

`AddDocumentationSearchSources()` adds all four documentation sources. `DocumentationSearchOptions` sets `MaxResultsPerSite` (5), `MaxPagesPerSite` (200), `MaxConcurrentRequests` (4), `CacheDuration` (1 hour) and `FirstSearchWaitBudget` (8 seconds): the first search on an unindexed site builds the corpus in the background and answers "still indexing" after the budget instead of blocking. Empty crawls are cached for only 5 minutes, and empty results tell the model rewording will not help. Its `UserAgent` (default `CrestApps-DocumentationBot/1.0`) is sent with every download; set your own, because firewalls refuse requests without a recognizable one:

```csharp
builder.Services.Configure<DocumentationSearchOptions>(options =>
{
    options.UserAgent = "MySite-DocsSearch/1.0 (+https://example.com)";
});
```

`DataSourceSearchToolSettings` holds `DataSourceId`, `RetrievalMode` (`DataSourceRetrievalMode.Chunk` or `Hierarchical`), `TopNDocuments`, `Strictness` and an OData `Filter`. Queries use the embedding deployment the index was built with. One call may carry up to three phrases; they are embedded in one batch, searched in parallel and merged with Reciprocal Rank Fusion under shared `[doc:N]` citations. `Hierarchical` returns whole source documents and degrades to chunks when they cannot be read.

## Who May Call an Instance

```csharp
instance.Put(new AIToolInstanceAccessMetadata
{
    Callers = AIToolCallers.Permissions,
    Permissions = ["ManageOrders"],
    Kind = AIToolKind.Write,
    RequiresApproval = true,
});
```

| Field | Values | Default |
|---|---|---|
| `Callers` | `Default`, `Anyone`, `SignedInUsers`, `Permissions` | `Default`: the application's default permission |
| `Permissions` | Permission names, any of which is enough | none |
| `Kind` | Raised to the source's minimum, never lowered | the source's minimum |
| `RequiresApproval` | Adds an approval before every call, which no profile policy lifts | from the kind |

- The access gate reads these on every path, so a caller who may not use an instance never sees it. A call is checked against the instance's current rule and settings, also in a long voice session.
- Saving refuses `Anyone` where the source or the kind (`Destructive`, `Security`) does not allow it, and `Permissions` without a name.
- `AIOptions.GetEffectiveAccess(instance)` returns the values that apply, and `CreateToolInstanceSubject(instance)` the gate's subject.
- A source declares its rules in `AIToolInstanceSourceEntry.Access` (`MinimumKind`, `MinimumKindResolver` per instance, `AllowsAnyone`).
- The MCP server and WebMCP expose an instance only when their settings do, it needs no approval, and the gate offers it to the client.

Permission names and the default permission are resolved by `IAIToolPermissionResolver`; see `crestapps-core-tool-access`.

For a condition a rule can't express, subclass the public `ToolInstanceRegistryProvider`, override `ShouldIncludeInstanceAsync(instance, context, cancellationToken)`, and register it with `useDefaultRegistry: false`:

```csharp
ai.AddToolInstances(toolInstances => toolInstances
    .AddYesSqlStores()
    .AddHttpApiRequestSource(),
    useDefaultRegistry: false);

builder.Services.AddScoped<IToolRegistryProvider, BusinessHoursToolInstanceRegistryProvider>();
```

The override only narrows what is offered; the gate still checks the rule. The provider skips unknown sources with a warning and catches exceptions from `CreateTool`.

## Upgrading Within 2.0 Previews

- **Existing instances need a rule or a default permission.** HTTP API request instances now need an approval, and instances of a source without `Access` are `Write`.
- `ToolInstanceRegistryProvider` entries carry an `AccessSubject`; a custom provider sets one too, or its entries are dropped.
- HTTP API OAuth 2.0 tokens are bound to the base URL and token endpoint they came from; every OAuth 2.0 instance requests a fresh token once after the upgrade.
- HTTP API request tools follow no redirects and refuse a model's path that leaves the configured one. Set the final address, and turn on `AllowModelProvidedQuery` for a tool whose model puts a query in its path.
- The documentation sitemap and search index sources read through size limits (`DocumentationToolConstants.MaxPageBytes`, `MaxSearchIndexBytes`); oversized pages are skipped.

## Upgrading from 1.x

- `ToolInstanceRegistryProvider`'s constructor takes `(IServiceProvider, ILogger<ToolInstanceRegistryProvider>)` and resolves `INamedCatalog<AIToolInstance>` lazily; subclasses written against samples that passed the catalog must change their base call.
- Instances that declare no parameters keep a byte-identical schema. Parameters are new and opt-in per source.
- New sources in 2.0: `AddDataSourceSearchSource()` and the live `AddWebsiteSearchSource()`. The sitemap source now follows sitemap indexes, gzip, feeds and `robots.txt`, and no longer blocks on a slow first crawl.
