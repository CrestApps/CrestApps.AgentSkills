---
name: crestapps-core-foundations
description: Skill for the CrestApps.Core foundation packages (CrestApps.Core.Abstractions, CrestApps.Core, CrestApps.Core.Infrastructure, CrestApps.Core.Support). Covers the CrestAppsCoreBuilder and feature builder layering, AddCoreServices, catalogs (IReadCatalog, ICatalog, INamedCatalog, ISourceCatalog, INamedSourceCatalog), catalog managers and AddCatalogManagers, ICatalogEntryHandler and CatalogEntryHandlerBase with ValidatingContext validation, QueryContext paging, multi-source binding sources (INamedCatalogSource, MultiSourceNamedCatalog), IStoreCommitter commit boundaries, CookieAuthenticationAntiforgeryEndpointFilter with AntiforgeryEndpointFilterOptions, IUserAccessor for hub-safe caller resolution, IODataValidator, keyed hashing and remote addresses with IKeyedHasher, IKeyedHashKeyStore, IRemoteAddressProtector and RemoteAddressStorageMode, and utilities such as UniqueId, JSOptions, RedactedSecret and DataProtectionHelper. Use it for custom catalogs, stores, handlers, or infrastructure on CrestApps.Core.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps.Core Foundations

You are a CrestApps.Core expert. Build on the framework contracts rather than on a specific store or provider.

## Package Layering

| Layer | Package | Contents |
|---|---|---|
| Abstractions | `CrestApps.Core.Abstractions` | `ExtensibleEntity`, `CatalogItem`, `SourceCatalogEntry`, `INameAwareModel`, `ISourceAwareModel`, `IDisplayTextAwareModel`, catalog and manager interfaces, handler contexts, `QueryContext`, `PageResult<T>`, `IStoreCommitter`, `IUserAccessor`, `UniqueId`, `IKeyedHasher`, `IKeyedHashKeyStore`, `IRemoteAddressProtector`, `RemoteAddressStorageMode`, `StoredRemoteAddress`, the feature builder classes |
| Core | `CrestApps.Core` | `AddCrestAppsCore(...)`, `AddCoreServices()`, `AddCatalogManagers()`, `AddCoreKeyedHasher()`, `AddCoreRemoteAddressProtector()`, `KeyedHasher`, `RemoteAddressProtector`, catalog managers, `CatalogEntryHandlerBase<T>`, multi-source catalogs, store-committer filters, `ODataFilterValidator`, `UserAccessor`, `JSOptions`, `DataProtectionHelper` |
| Infrastructure | `CrestApps.Core.Infrastructure.Abstractions`, `CrestApps.Core.Infrastructure` | indexing contracts (`ISearchIndexManager`, `IIndexProfileHandler`), `DataSourceConstants`, `DocumentIndexConstants`, `RedactedSecret`, `DictionaryExtensions` |
| Utilities | `CrestApps.Core.Support` | string, enum, date and JSON helpers |

`AddCrestAppsCore(...)` creates the root `CrestAppsCoreBuilder` and registers `ExtensibleEntityJsonOptions` plus the hosted service that applies them. `AddIndexingServices(...)` on the root creates `CrestAppsIndexingBuilder`. `AddAISuite(...)` creates `CrestAppsAISuiteBuilder`, which hosts the feature builders (`CrestAppsChatInteractionsBuilder`, `CrestAppsDocumentProcessingBuilder`, `CrestAppsDocumentIngestionBuilder`, `CrestAppsAIMemoryBuilder`, `CrestAppsAIPersonasBuilder`, `CrestAppsAIToolInstancesBuilder`, `CrestAppsA2AClientBuilder`, `CrestAppsMcpClientBuilder`, `CrestAppsMcpServerBuilder`). Every builder method maps to an `IServiceCollection` extension such as `AddCoreAIServices()`, so a host can still call the lower-level methods directly.

`AddCoreServices()` registers scoped `IODataValidator` (`ODataFilterValidator`), singleton `IHttpContextAccessor` and singleton `IUserAccessor` (`UserAccessor`). `AddAISuite(...)` calls it for you.

## Catalogs and Managers

- `IReadCatalog<T>`: `FindByIdAsync`, `GetAllAsync`, `GetAsync(ids)`, `PageAsync(page, pageSize, queryContext)`.
- `ICatalog<T>`: adds `CreateAsync`, `UpdateAsync`, `DeleteAsync`.
- `INamedCatalog<T>`: adds `FindByNameAsync`. `ISourceCatalog<T>`: adds `GetAsync(source)`. `INamedSourceCatalog<T>`: adds `GetAsync(name, source)`.
- Every member takes an optional `CancellationToken`.
- Resolve a catalog for raw persistence. Resolve a manager (`ICatalogManager<T>`, `INamedCatalogManager<T>`, `ISourceCatalogManager<T>`, `INamedSourceCatalogManager<T>`) when handlers must run. `AddCatalogManagers()` registers the open-generic managers; both store packages call it.
- Managers run handlers in this order: `NewAsync` runs `Initializing` then `Initialized` and assigns `ItemId` with `UniqueId.GenerateId()`; `ValidateAsync` runs `Validating` then `Validated`; `CreateAsync`, `UpdateAsync` and `DeleteAsync` run their before and after events around the catalog call; reads run `Loaded`.
- `CreateAsync` and `UpdateAsync` do **not** validate. Call `ValidateAsync` first and stop when `Succeeded` is false.
- Handler exceptions are caught and logged by `HandlerExtensions.InvokeAsync`, so throwing in a handler never blocks a save. Report problems through `ValidatingContext<T>.Result.Fail(...)`.
- `QueryContext` has `Name`, `Source` and `Sorted`. `PageResult<T>` has `Count` and `Entries`.

### Custom Model, Handler, and Manager

```csharp
using System.ComponentModel.DataAnnotations;
using CrestApps.Core;
using CrestApps.Core.Handlers;
using CrestApps.Core.Models;
using CrestApps.Core.Services;

namespace MyApp.Catalogs;

public sealed class TicketCategory : CatalogItem, INameAwareModel
{
    public string Name { get; set; }

    public string Description { get; set; }
}

public sealed class TicketCategoryHandler : CatalogEntryHandlerBase<TicketCategory>
{
    private readonly INamedCatalog<TicketCategory> _catalog;

    public TicketCategoryHandler(INamedCatalog<TicketCategory> catalog)
    {
        _catalog = catalog;
    }

    public override async Task ValidatingAsync(
        ValidatingContext<TicketCategory> context,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(context.Model.Name))
        {
            context.Result.Fail(new ValidationResult("A name is required.", [nameof(TicketCategory.Name)]));

            return;
        }

        var existing = await _catalog.FindByNameAsync(context.Model.Name, cancellationToken);

        if (existing is not null && existing.ItemId != context.Model.ItemId)
        {
            context.Result.Fail(new ValidationResult("The name is already used.", [nameof(TicketCategory.Name)]));
        }
    }
}

public sealed class TicketCategoryService
{
    private readonly INamedCatalogManager<TicketCategory> _manager;

    public TicketCategoryService(INamedCatalogManager<TicketCategory> manager)
    {
        _manager = manager;
    }

    public async Task<ValidationResultDetails> CreateAsync(
        string name,
        string description,
        CancellationToken cancellationToken = default)
    {
        var category = await _manager.NewAsync(name, cancellationToken: cancellationToken);
        category.Description = description;

        var result = await _manager.ValidateAsync(category, cancellationToken);

        if (result.Succeeded)
        {
            await _manager.CreateAsync(category, cancellationToken);
        }

        return result;
    }
}
```

Register the catalog with the store package the host uses, then the handler and service:

```csharp
using CrestApps.Core;
using CrestApps.Core.Data.EntityCore.Services;

// Entity Framework Core (CrestApps.Core.Data.EntityCore)
builder.Services.AddNamedDocumentCatalog<TicketCategory, NamedDocumentCatalog<TicketCategory>>();

// or YesSql (CrestApps.Core.Data.YesSql); also register the index provider and create its table
// builder.Services.AddYesSqlNamedDocumentCatalog<TicketCategory, TicketCategoryIndex>("App");

builder.Services.AddScoped<ICatalogEntryHandler<TicketCategory>, TicketCategoryHandler>();
builder.Services.AddScoped<TicketCategoryService>();
```

`AddDocumentCatalog`, `AddNamedDocumentCatalog`, `AddSourceDocumentCatalog` and `AddNamedSourceDocumentCatalog` are defined in `CrestApps.Core.Abstractions` and take the model and the concrete catalog type. See `crestapps-core-entitycore-stores` and `crestapps-core-yessql-stores` for the backend-specific catalog types and indexes.

## Multi-Source Binding Sources

Connections and deployments merge configuration, database, and custom sources. `MultiSourceNamedCatalog<T>` and `MultiSourceNamedSourceCatalog<T>` order the registered `INamedCatalogSource<T>` or `INamedSourceCatalogSource<T>` instances by `Order`, keep the first entry for each name, and send writes to the first writable source (`IWritableNamedCatalogSource<T>`). Database sources use `Order = 0`, configuration sources `Order = 100`.

```csharp
using CrestApps.Core.AI.Models;
using CrestApps.Core.Services;

namespace MyApp.Deployments;

public sealed class PlatformDeploymentSource : INamedSourceCatalogSource<AIDeployment>
{
    private readonly IPlatformDeploymentClient _client;

    public PlatformDeploymentSource(IPlatformDeploymentClient client)
    {
        _client = client;
    }

    public int Order => 50;

    public async ValueTask<IReadOnlyCollection<AIDeployment>> GetEntriesAsync(
        IReadOnlyCollection<AIDeployment> knownEntries,
        CancellationToken cancellationToken = default)
    {
        var knownNames = knownEntries
            .Select(entry => entry.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var deployments = await _client.GetDeploymentsAsync(cancellationToken);

        return deployments
            .Where(deployment => !knownNames.Contains(deployment.Name))
            .ToArray();
    }
}
```

```csharp
builder.Services.TryAddEnumerable(
    ServiceDescriptor.Scoped<INamedSourceCatalogSource<AIDeployment>, PlatformDeploymentSource>());
```

`WritableCatalogBindingSource<T>` and `WritableNamedCatalogBindingSource<T>` wrap an existing catalog as an `Order = 0` writable source; the store packages use them in `AddEntityCoreNamedSourceBindingSource<T>()` and `AddYesSqlNamedSourceBindingSource<T, TIndex>()`.

## Commit Boundaries

The first-party stores stage writes and flush them through scoped `IStoreCommitter.CommitAsync()`.

- MVC: `AddControllersWithViews().AddCrestAppsStoreCommitterFilter()` commits after each action that did not throw.
- Minimal APIs: `.AddEndpointFilter<StoreCommitterEndpointFilter>()` (namespace `CrestApps.Core.Filters`) commits after the handler.
- SignalR: `AddSignalR().AddCrestAppsStoreCommitterFilter()`, or `.AddSignalR(addStoreCommitterFilter: true)` on the AI suite builder.
- Background work: create a scope, write, then call `CommitAsync()` on that scope's `IStoreCommitter`.
### Antiforgery for Minimal APIs

`CookieAuthenticationAntiforgeryEndpointFilter` (namespace `CrestApps.Core.Filters`) validates the antiforgery token (the `RequestVerificationToken` header or the form field) of a request whose credential the browser attaches by itself: a cookie, or the `Authorization` header of Negotiate, NTLM and Basic. A request needs no token only when every authenticated identity has an authentication type in `AntiforgeryEndpointFilterOptions.NonCookieAuthenticationTypes` (`Bearer`, `Api`, `ApiKey`, `OpenIddict.Validation.AspNetCore` by default; it is the identity's authentication type, not the scheme name), or when it is anonymous and carries none of the `AmbientCookieNames`. Keep `DisableAntiforgery()` on the endpoint so the middleware does not validate twice, and register `AddAntiforgery()`.

```csharp
using CrestApps.Core.Filters;

builder.Services.Configure<AntiforgeryEndpointFilterOptions>(options =>
{
    options.NonCookieAuthenticationTypes.Add("MyApiKey"); // ClaimsIdentity.AuthenticationType your API handler sets
});

app.MapPost("/api/my-upload", HandleUploadAsync)
    .DisableAntiforgery()
    .AddEndpointFilter<CookieAuthenticationAntiforgeryEndpointFilter>();
```

The chat document upload and remove endpoints use it (see `crestapps-core-chat-interactions`).

- The filters resolve `IStoreCommitter` from DI. `NoOpStoreCommitter` is internal and is never registered, so register a store package (or your own scoped committer) before adding a filter.

## Caller Identity

Resolve the caller through `IUserAccessor.User`, not `IHttpContextAccessor`. SignalR hub methods run outside the request pipeline, so `HttpContext` is often null there. The default `UserAccessor` returns the principal a hub assigned for the current invocation and falls back to the HTTP request principal. A null `User` means a trusted server-side invocation (for example a background task), not an anonymous caller.

## Keyed Hashing and Remote Addresses

A feature that records the network address a request came from keeps it through one shared helper in `CrestApps.Core.Security`, so every feature offers the same choices and hashes the same way. The AI chat's visitor identity uses it (`crestapps-core-prompt-security`).

```csharp
using CrestApps.Core;

builder.Services.AddCoreRemoteAddressProtector(); // IKeyedHasher and IRemoteAddressProtector
// builder.Services.AddCoreKeyedHasher();         // IKeyedHasher only
```

`AddCoreServices()` does not register them; `AddCoreAIChatInteractions()` calls `AddCoreRemoteAddressProtector()` for you.

| Service | Implementation | Lifetime | Purpose |
|---|---|---|---|
| `IKeyedHasher` | `KeyedHasher` | Singleton | `Hash(purpose, value)` returns an HMAC-SHA256 of the purpose, a line break and the value, in upper-case hex, so a value can be matched later without being kept. `EnsureKeyAsync()` loads the key |
| `IRemoteAddressProtector` | `RemoteAddressProtector` | Singleton | `Store`, `Matches`, `Reveal` and `Convert` an address as a `RemoteAddressStorageMode` says |
| `IKeyedHashKeyStore` | `YesSqlKeyedHashKeyStore`, `EntityCoreKeyedHashKeyStore`, or an internal in-memory fallback | Singleton (YesSql, in-memory), scoped (EntityCore) | Keeps the hasher's protected key |

`RemoteAddressStorageMode` is `Disabled` (keeps nothing), `Hashed` (a keyed hash that can confirm an address but not show it), `PlainText` or `Encrypted` (Data Protection). An IPv4 address mapped to IPv6 is kept as IPv4.

```csharp
var stored = remoteAddressProtector.Store("MyFeature.SignUpAddress", address, RemoteAddressStorageMode.Hashed);

// Later, without ever having kept the address itself:
var sameVisitor = remoteAddressProtector.Matches("MyFeature.SignUpAddress", stored, otherAddress);
```

- `StoredRemoteAddress` holds the `Mode` with the `Value`. `Convert` keeps a record another way after the setting changes; a hash stays a hash, because it can't give the address back. The purpose separates features: a hash or cipher made for one purpose never matches or decrypts for another.
- The key is 256 random bits, made once and kept by the `IKeyedHashKeyStore`, protected by Data Protection with the purpose `CrestApps.Core.KeyedHashKey` (`KeyedHasher.KeyProtectionPurpose`). It never goes into options or site settings, which are exported. Persist the Data Protection key ring and share it between instances; when the ring that protected the key is lost, the key is replaced, an error is logged, and older hashes stop matching once.
- A hosted service loads the key at startup. A host that runs no hosted services calls `IKeyedHasher.EnsureKeyAsync()` when it starts; otherwise its first hash waits for the store. When the key can't be loaded, `Hash` throws and the store is tried again only after 30 seconds.
- `AddCoreYesSqlDataStore` and `AddCoreEntityCoreDataStore` register a key store that adds no table. A host with its own persistence implements `IKeyedHashKeyStore` and registers it with `services.Replace(...)`: `AddProtectedKeyAsync` adds the key in one atomic step and returns the key the store keeps, or throws when another instance's key was saved first; `ReplaceProtectedKeyAsync` replaces an unreadable key only while the store still keeps it. `KeyedHasher` resolves the store in a scope of its own, so it may be scoped. Without a key store the key lives in memory, a warning is logged, and hashes stop matching after a restart.

## OData Filters

Validate user-supplied filters with `IODataValidator.IsValidFilter(filter)` before handing them to an `IODataFilterTranslator`. The validator checks syntax only; the search backend performs full validation. Replace it with `services.AddScoped<IODataValidator, MyValidator>()` for stricter rules such as a field allow-list.

## Utilities

- `UniqueId.GenerateId()` and `UniqueId.IsValid(id)` create and check the 26-character item identifiers.
- `JSOptions.Default`, `JSOptions.CaseInsensitive` and `JSOptions.Indented` are shared read-only `JsonSerializerOptions`.
- `JsonExtensions.FromObject(...)` and the `Clone()` helpers copy property bags and `JsonObject` values.
- `DataProtectionHelper.Unprotect(protector, value, logger, message)` unprotects a secret and logs instead of throwing.
- `RedactedSecret` keeps secrets out of logs and UI output.
- `DataSourceConstants.ColumnNames` names the data-source knowledge index fields and `DocumentIndexConstants.ColumnNames` the uploaded-document chunk fields; they are different index schemas.

## Upgrading Within 2.0 Previews

- Remote addresses are kept through `IRemoteAddressProtector` and hashed with `IKeyedHasher` (a random key in the data store) instead of a salt. `RemoteAddressStorageMode` replaces the obsolete `AIVisitorRemoteAddressMode` (same names and values).
- The packages target `net10.0` and `net11.0`. On `net11.0` the `Microsoft.Extensions.*` abstractions they reference resolve to 11.0.0; on `net10.0` they stay on 10.0.x.

## Upgrading from 1.x

- Every type now lives in a file named after it (226 types moved, for example each YesSql `*Index` and `*IndexProvider`). Namespaces and members did not change, so code that compiles against 1.x still compiles.
- Feature builders added in 2.0 include `CrestAppsDocumentIngestionBuilder` and `CrestAppsAIPersonasBuilder`.
