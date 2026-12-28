---
name: crestapps-core-copilot-orchestrator
description: Skill for the GitHub Copilot orchestrator in CrestApps.Core 2.0, a named IOrchestrator ("copilot") built on the GitHub Copilot SDK. Covers AddCopilotOrchestrator and AddCoreAICopilotOrchestrator registration, the automatic Copilot CLI acquisition with its shared cache and npm registry MSBuild properties, binding CopilotOptions yourself, the NotConfigured, GitHubOAuth and ApiKey (BYOK) authentication modes and what each requires, implementing ICopilotCredentialStore or using JsonFileCopilotCredentialStore, GitHubOAuthService authorization, callback state validation and model listing, the profile's own GitHub token, CopilotSessionMetadata model, permission and reasoning-effort overrides, how tools reach the SDK, isolation of the Copilot runtime from the host, SessionTimeout, and its limits around MCP, deployments and usage metering. Use it when running profiles on a Copilot subscription or an OpenAI-compatible BYOK endpoint through Copilot, or when Copilot reports it is not configured.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps.Core Copilot Orchestrator

`CrestApps.Core.AI.Copilot` adds `CopilotOrchestrator`, an `IOrchestrator` named `"copilot"` (title **Copilot**), which runs a turn through the GitHub Copilot SDK and its CLI instead of the default pipeline.

## Guidelines

- Choose GitHub OAuth when each user brings a Copilot subscription. Choose `ApiKey` (BYOK) for one shared OpenAI-compatible, Azure or Anthropic endpoint.
- Treat `NotConfigured` as intentionally disabled; editors should show a warning instead of Copilot fields while it is selected.
- Bind `CopilotOptions` yourself; the package reads no configuration section.
- GitHub OAuth needs an `ICopilotCredentialStore`. BYOK does not.
- Copilot does not use AI connections, deployments, deployment capabilities or deployment model parameters, and its SDK-managed requests are not recorded by usage metering.

## Registration

```csharp
using CrestApps.Core.AI.Copilot;
using CrestApps.Core.AI.Copilot.Models;

builder.Services.AddCrestAppsCore(crestApps => crestApps
    .AddAISuite(ai => ai
        .AddCopilotOrchestrator()
    )
);

builder.Services.Configure<CopilotOptions>(builder.Configuration.GetSection("Copilot"));
```

Raw form: `builder.Services.AddCoreAICopilotOrchestrator();` after `AddCoreAIServices()` and `AddCoreAIOrchestration()`. It registers a named `HttpClient` with the standard resilience handler, the orchestrator, `GitHubOAuthService`, `CopilotChatInteractionSettingsHandler`, `CopilotOrchestrationContextHandler` and `CopilotOptionsValidator`.

Referencing the package downloads the Copilot CLI during build into `runtimes/<rid>/native/`. It caches the CLI machine-wide under the NuGet packages folder and resolves the npm registry from `NPM_CONFIG_REGISTRY` or `npm config get registry`. Override only when needed with the MSBuild properties `CopilotUseSharedCliCache`, `CopilotCliCacheDir`, `CopilotResolveNpmRegistry` and `CopilotNpmRegistryUrl`; the SDK's `CopilotCliBinaryPath` and `CopilotSkipCliDownload` still win.

## Authentication Modes

| `CopilotAuthenticationType` | Required for the orchestrator to run |
|---|---|
| `NotConfigured` | Never runs |
| `GitHubOAuth` | `ClientId`, `ClientSecret` (`Scopes` default `user:email`, `read:org`) and a GitHub token: the profile's own, else that of the signed-in person the run acts as |
| `ApiKey` | `ProviderType`, `BaseUrl`, `DefaultModel`; for `azure` also `ApiKey` and `AzureApiVersion` |

`CopilotOptionsValidator` fails when `ClientId` or `ClientSecret` is missing in OAuth mode, or `ApiKey` is missing in BYOK mode. When the runtime check fails, a turn answers "Copilot is not configured and cannot be used until it has been configured."

```json
{
  "Copilot": {
    "AuthenticationType": "ApiKey",
    "ProviderType": "openai",
    "BaseUrl": "https://api.openai.com/v1",
    "ApiKey": "sk-...",
    "DefaultModel": "gpt-4o",
    "WireApi": "completions"
  }
}
```

```json
{
  "Copilot": {
    "AuthenticationType": "GitHubOAuth",
    "ClientId": "Iv1.abc123",
    "ClientSecret": "your-client-secret",
    "Scopes": [ "user:email", "read:org" ]
  }
}
```

A run in OAuth mode takes the profile's `CopilotSessionMetadata.ProtectedAccessToken` for every caller, else the token of the person it acts as. Visitors, workflows, post-session work and other service identities only ever use the profile's token. Without one the run is refused before any tool loads, with an `ErrorContent` whose `ErrorCode` is `MissingGitHubToken`.

`CopilotOptions.SessionTimeout` (15 minutes; more than zero, at most one day) ends a session that has not finished.

## Credential Store

```csharp
public interface ICopilotCredentialStore
{
    Task<CopilotProtectedCredential> GetProtectedCredentialAsync(string userId, CancellationToken cancellationToken = default);
    Task SaveProtectedCredentialAsync(string userId, CopilotProtectedCredential credential, CancellationToken cancellationToken = default);
    Task ClearCredentialAsync(string userId, CancellationToken cancellationToken = default);
}
```

`CopilotProtectedCredential` carries `GitHubUsername`, `ProtectedAccessToken`, `ProtectedRefreshToken`, `ExpiresAt` and `UpdatedUtc`; the tokens arrive already protected. No refresh token or expiry is stored: when a token stops working, the user connects again. Scope storage by user (and tenant). For development, the shipped `JsonFileCopilotCredentialStore` writes one file per user under `App_Data/CopilotCredentials`:

```csharp
builder.Services.AddScoped<ICopilotCredentialStore, JsonFileCopilotCredentialStore>();
```

Use a database-backed store in production.

## OAuth Flow

```csharp
using System.Security.Claims;
using CrestApps.Core.AI.Copilot.Services;
using Microsoft.AspNetCore.Mvc;

[Route("copilot")]
public sealed class CopilotAuthController : Controller
{
    private readonly GitHubOAuthService _oauthService;

    public CopilotAuthController(GitHubOAuthService oauthService)
    {
        _oauthService = oauthService;
    }

    [HttpGet("connect")]
    public IActionResult Connect(string returnUrl = "/")
    {
        var callbackUrl = Url.Action(nameof(Callback), null, null, Request.Scheme);

        return Redirect(_oauthService.GetAuthorizationUrl(callbackUrl, returnUrl));
    }

    [HttpGet("callback")]
    public async Task<IActionResult> Callback(string code, string state, CancellationToken cancellationToken)
    {
        if (!_oauthService.TryValidateCallbackState(state, out var returnUrl))
        {
            return BadRequest();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        await _oauthService.ExchangeCodeForTokenAsync(code, userId, cancellationToken);

        return LocalRedirect(returnUrl);
    }
}
```

`GetAuthorizationUrl` writes a protected, ten-minute state cookie (named `__Host-crestapps-gh-oauth-state` over HTTPS, so a sibling subdomain cannot plant it) and sends a `RandomNumberGenerator` nonce as `state`. The state records the signed-in user, and `TryValidateCallbackState` succeeds only for that same user, deletes the cookie after it validates (one round trip cannot be replayed), and returns only a local return URL (or `__popup__`). Both need an `HttpContext`: `GetAuthorizationUrl` throws `InvalidOperationException` without one, and validation fails. Other members: `GetCredentialAsync`, `GetProtectedCredentialsAsync`, `GetValidAccessTokenAsync` (the stored token, never refreshed), `IsAuthenticatedAsync`, `ListModelsAsync` and `DisconnectAsync`, all keyed by user id.

## Session Metadata

`CopilotSessionMetadata` on a profile or chat interaction overrides `CopilotModel`, `IsAllowAll` (approve every permission request of the session, default `false`, read only from an `AIProfile`, stored in JSON as `AllowAllPermissions`), and `ReasoningEffort` (`CopilotReasoningEffort.None`, `Low`, `Medium`, `High`), and records `GitHubUsername` plus protected tokens in OAuth mode.

```csharp
profile.OrchestratorName = "copilot";
profile.Put(new CopilotSessionMetadata { CopilotModel = "gpt-4o", ReasoningEffort = CopilotReasoningEffort.Low });
```

## How a Turn Runs

1. In OAuth mode the GitHub token is resolved, or the run is refused.
2. Tools come from `IToolRegistry` (the ones the access gate offers the caller), without the MCP tool entries, and go through `IToolMaterializer`. `DisableTools` gives none.
3. A session config is built with streaming, the model (`CopilotModel` or `DefaultModel`), the tools and the system message. Only the tools handed over are available (`custom:*`): the runtime's built-in shell, file and fetch tools and any MCP tools it finds itself are always excluded.
4. BYOK sets the provider type, base URL, key, `WireApi` and Azure API version.
5. MCP connections are only named in the system message. The model reaches their accepted tools through the `mcp_invoke` system tool, limited to what the request selected (see `crestapps-core-mcp`).

Each call runs as the request's caller and is checked by the access gate. Without `IsAllowAll` the session approves calls of the tools handed over and denies every other request, logging it at Warning. This orchestrator cannot pause for an approval, so a tool that requires one answers that it was not run, unless the profile's `AIToolApprovalSettings` lets that kind run without asking.

A message can't join a running Copilot answer, because the SDK runs the tools itself: **Send now** in the chat stops the answer and starts a new turn.

### Isolation From the Host

The runtime is always a separate process over stdio, with an empty private temporary folder per request (deleted afterwards) as its home and working directory. It loads no custom instructions, hooks, skills, plugins or MCP configuration from the machine, never signs in with the account the site runs as, and gets only an allow-list of environment variables (`PATH`, locale, Windows system variables, proxy and certificate settings, `COPILOT_CLI_PATH`). `GITHUB_TOKEN`, `GH_TOKEN` and other secrets never reach it.

The Copilot CLI makes its own model requests. Register a `CopilotRequestHandler` (an experimental Copilot SDK API, `GHCP001`) to send them through an `HttpClient` you choose; the orchestrator passes it as `CopilotClientOptions.RequestHandler`. WebSocket connections reach the handler too, but it opens them with its own `ClientWebSocket`.

```csharp
#pragma warning disable GHCP001 // The request handler API of the Copilot SDK is experimental.
builder.Services.AddHttpClient("CopilotModelRequests", client => client.Timeout = Timeout.InfiniteTimeSpan);
builder.Services.AddSingleton(services => new CopilotRequestHandler(
    services.GetRequiredService<IHttpClientFactory>().CreateClient("CopilotModelRequests")));
#pragma warning restore GHCP001
```

## Troubleshooting

- **"Copilot is not configured..."**: the mode's required values are missing (see the table), usually because nothing bound `CopilotOptions`.
- **Build fails downloading the CLI behind a proxy**: set `CopilotNpmRegistryUrl` or `NPM_CONFIG_REGISTRY`, or point `CopilotCliCacheDir` at a pre-seeded cache.
- **"Copilot is not signed in to GitHub for this request..."**: neither the profile nor the caller has a GitHub token. Connect an account to the profile for visitors and background work.
- **A profile lost its allow-all setting**: the old `IsAllowAll` JSON key is no longer read; turn it on again (`AllowAllPermissions`).
- **OAuth callback rejected**: the state cookie expired, was already used, the callback ran on a different host than the connect request, or a different user (or a signed-out browser) completed the flow.

## Upgrading Within 2.0 Previews

- `IsAllowAll` defaults to `false` and is ignored on chat interactions. The runtime's shell, file and fetch tools are gone; give the profile CrestApps tools instead.
- Profiles used by visitors, workflows or people without a GitHub connection need their own GitHub token.
- `GitHubOAuthService` binds the OAuth state to the user who started the flow, deletes the state cookie once it validates, and throws from `GetAuthorizationUrl` without an `HttpContext`.

## Upgrading from 1.x

- Match the current `ICopilotCredentialStore` signatures, which take a `CancellationToken`; stores written against older samples without it no longer compile.
- Validate the OAuth `state` with `TryValidateCallbackState`; it is a nonce backed by a protected cookie, not the return URL that older samples redirected to.
- The removed deployment purpose and the new deployment capabilities do not affect Copilot.
