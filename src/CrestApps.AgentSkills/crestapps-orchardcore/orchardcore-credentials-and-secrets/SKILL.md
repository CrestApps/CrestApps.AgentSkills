---
name: orchardcore-credentials-and-secrets
description: Skill for using Orchard Core Secrets (OrchardCore.Secrets) with the credentials of CrestApps Orchard Core modules. Covers which API keys, passwords, client secrets and connection strings accept a secret (AI connections, data sources, deployments, MCP and A2A, tool instances, Telnyx, Asterisk, Stripe, EasyPost, TaxJar, do-not-call registries, phone verification, maps, agent feeds, data connections), the SecretName setting properties and the SecretReferences entry of records, the View secrets permission, what happens when a secret changes or is deleted, credentials that stay with their server when a record moves, recipes and deployment plans, and offering the same choice in a module with StoredSecret, ApplySecretAsync, ReadSecretAsync and the secret-input tag helper. Use this skill when requests mention storing a CrestApps API key as a secret, rotating a credential, or a credential that reads as not entered. Strong matches include SecretReferences, ApiKeySecretName, StoredSecret and SecretInputViewModel.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Credentials and Orchard Core Secrets

## Keep a Credential in One Place

You are an Orchard Core expert. Set up, deploy and extend CrestApps modules so their credentials come from Orchard Core Secrets. While `OrchardCore.Secrets` is on, each field below offers **User-specified value** or **Use a secret**. Without it the field is a password box, and the value is encrypted and kept with the settings. For creating stores and secrets see the framework skill `orchardcore-secrets`.

### Guidelines

- A setting stores only the secret's name. When it references a secret, its protected value is removed.
- Use text secrets. Choosing one needs the **View secrets** permission; saving a page that already uses the secret doesn't, unless the record moves to another server.
- No CrestApps feature needs `OrchardCore.Secrets` for these fields, except Plaid and Mailing Lists Mailchimp, which keep their credentials only in a secret.
- Never write a credential's clear value in a recipe that is kept in source control. Create the secret on each site and name it in the recipe.
- A secret that is deleted or can't be read is never replaced by an older stored value: the credential reads as not entered, and the log names the missing secret.
- All recipe JSON must be wrapped in `{ "steps": [...] }`.
- All C# classes must use the `sealed` modifier, except View Models.

## Settings

| Settings object | Secret name properties |
|---|---|
| `TelnyxSettings` | `ApiKeySecretName`, `TurnCredentialSecretName` |
| `TelnyxSmsSettings` | `ApiKeySecretName` |
| `AsteriskSettings` | `PasswordSecretName`, `TurnSharedSecretSecretName`, `PjsipRealtimeConnectionStringSecretName` |
| `StripeSettings` | `LivePrivateSecretSecretName`, `LiveWebhookSecretSecretName`, `TestPrivateSecretSecretName`, `TestWebhookSecretSecretName` |
| `EasyPostSettings`, `TaxJarSettings`, `GooglePlacesSettings` | `ApiKeySecretName` |
| `GoogleMapsSettings`, `AzureMapsSettings` | `KeySecretName` |
| `CanadaDnclRegistrySettings`, `UsaFtcDncRegistrySettings` | `ApiKeySecretName` |
| `AbstractApiPhoneNumberVerificationSettings`, `VeriphonePhoneNumberVerificationSettings` | `ApiKeySecretName` |
| `TwilioPhoneNumberVerificationSettings` | `ApiKeySecretSecretName`, `AuthTokenSecretName` |
| `ClaudeSecretSettings` | `ApiKeySecretName` |
| `CopilotSecretSettings` | `ApiKeySecretName`, `ClientSecretSecretName` |
| `McpServerSettings` | `ApiKeySecretName` (a typed key is kept only as its hash) |
| `EmailInboundSettings` | `MailgunSigningKeySecretName` |
| `SubscriptionOnboardingSettings` | `ConnectionStringSecretName` |
| `AgentFeedSettings` | `Sftp.PasswordSecretName`, `Sftp.PrivateKeyPassphraseSecretName`, `FeedApiTargets[].BearerTokenSecretName` |

## Records

AI records keep the names in `Properties.SecretReferences.Names`, by credential: OpenAI, Azure OpenAI and Azure AI Inference connections, AI data sources, AI deployments with their own connection (Azure Speech, ElevenLabs, Cartesia), MCP (SSE) and A2A connections, FTP and SFTP file sources and MCP resources, and HTTP API and Algolia tool instances. A data connection (`orchardcore-data-connectors`) uses `DataConnection.SecretNames`. The **Send Signed Webhook** workflow task has `SecretName`.

```json
{
  "steps": [
    {
      "name": "McpConnection",
      "Connections": [
        {
          "DisplayText": "Orders",
          "Source": "sse",
          "Properties": {
            "SseMcpConnectionMetadata": {
              "Endpoint": "https://mcp.example.com/sse",
              "AuthenticationType": "ApiKey"
            },
            "SecretReferences": { "Names": { "ApiKey": "McpConnection.ApiKey" } }
          }
        }
      ]
    }
  ]
}
```

These never use a secret: private keys in PEM format, the SMTP and IMAP passwords of a business email address, the secret parameters of a tool instance, and values the site makes (PINs, webhook keys, generated API keys).

## When a Record Moves to Another Server

A credential stays with the server it was entered for, whether the record holds its value or the name of a secret. Another scheme, host or port is another server; another path is not. A connection also moves when it changes to another AI provider, or starts to sign in with OAuth 2.0. This holds for AI provider connections, deployments, data sources, file sources, MCP and A2A connections, MCP resources, tool instances, data connections, and the Claude and Copilot settings.

| Where | What happens |
|---|---|
| In an editor | Enter the value again. Keeping the secret needs **View secrets** |
| In a recipe | A step that moves the record without the value, or without naming the secret again, removes both and logs a warning. MCP and A2A steps report an error when the sign-in needs the credential |
| In `api/ai/v1` | The call is refused until it sends the value, or the caller has **View secrets** |
| In a chat with the AI Agent | The tool refuses; change it on the page |

For Claude and Copilot, a `Settings` step that changes the base URL must name the secret again in `ClaudeSecretSettings` or `CopilotSecretSettings` in the same step.

## Changing a Secret

Most credentials are read on each use, so a changed secret works from the next call, and the MCP server's key within 5 seconds. Stripe, TaxJar, Telnyx and GitHub Copilot keep the credential in memory: open their settings page and save it. Asterisk uses the new password for calls at once, but its event listener keeps the old one until the site restarts.

An optional credential (a passphrase, a proxy password) has a **Remove** check box, which removes the value or the reference, not the secret.

## Recipes and Deployment

Plans export a secret's name, never its value. Create the secret on the other site first.

- In `StripeSettings`, `TelnyxSettings`, `TelnyxSmsSettings` and `AsteriskSettings`, a clear value replaces the reference, a name replaces the stored value, and neither keeps what the site has.
- The `Settings` step replaces the whole settings object, so list the secret name with its other properties.
- For a record with `SecretReferences`, a value replaces the reference and a name replaces the value. A step that gives neither, or an empty value, keeps what the record has while it stays on the same server. For a tool instance, a provider connection or a deployment, `null` removes the value.
- Encrypted text, such as from an old export, is not accepted as a credential. Plans leave credentials out: enter them again on a new site, or name a secret.

## Offer the Choice in Your Module

Keep the protected property and add a `{Property}SecretName` next to it. `StoredSecret` (`CrestApps.OrchardCore.Core.Security`, package `CrestApps.OrchardCore.Core`) holds both. The view model property is a `SecretInputViewModel`.

```csharp
// Edit
model.ApiKey = new StoredSecret(settings.ApiKey, settings.ApiKeySecretName).ToInput();

// Update: protects a new value, keeps the stored one when blank, or stores the secret's name.
(settings.ApiKey, settings.ApiKeySecretName) = await _serviceProvider.ApplySecretAsync(
    MySettings.ProtectionPurpose,
    new StoredSecret(settings.ApiKey, settings.ApiKeySecretName),
    model.ApiKey,
    context.Updater.ModelState,
    $"{Prefix}.{nameof(model.ApiKey)}");

// Read
var apiKey = await _serviceProvider.ReadSecretAsync(
    MySettings.ProtectionPurpose,
    new StoredSecret(settings.ApiKey, settings.ApiKeySecretName),
    _logger);
```

With `@addTagHelper *, OrchardCore.Secrets.Abstractions` in `_ViewImports.cshtml`:

```html
<secret-input asp-for="ApiKey" secret-name="MyService.ApiKey" />
<span asp-validation-for="ApiKey" class="text-danger"></span>
```

- Save through `ApplySecretAsync`, not Orchard Core's `UpdateAsync`: it checks **View secrets** and reports errors on the field.
- `ReadSecretAsync` returns nothing both when no credential is stored and when it can't be read. Code that checks a signature must refuse when `StoredSecret.IsSet` is true and nothing comes back; `ReadRequiredSecretAsync` throws instead.
- For an `IConfigureOptions<T>`, read with `ReadOptionsSecret<TOptions>` and register `AddSecretOptionsCache<TOptions>()`. Don't keep a key that lets others in, such as an API's key, in options.
- For an `ExtensibleEntity` record use `SetSecretName` and `GetStoredSecret`, and register `ImportedCredentialHandler<T>` so a recipe can replace a secret with a value.
- When the same editor changes the address the credential is sent to, save it with `CredentialEditor.ApplySecretAsync` and tell it whether the address moved. In a catalog handler, call `RemoveMovedSecretNames` when a recipe moves the record.

## Troubleshooting

- **The field says which secret it needs**: `OrchardCore.Secrets` is off, or the secret was deleted. Turn it on, create the secret, or type a value.
- **A Mailgun webhook is refused after a secret was removed**: its signature can't be checked without the key.
- **The provider still uses the old key**: save its settings page (Stripe, TaxJar, Telnyx, Copilot).
- **An API call to `api/ai/v1/data-sources` is refused**: naming a new secret needs **View secrets** too.
