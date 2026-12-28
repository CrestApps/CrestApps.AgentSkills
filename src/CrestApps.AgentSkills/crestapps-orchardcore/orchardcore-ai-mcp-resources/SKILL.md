---
name: orchardcore-ai-mcp-resources
description: Skill for exposing FTP, FTPS and SFTP files as MCP resources with the CrestApps Orchard Core modules CrestApps.OrchardCore.AI.Mcp.Resources.Ftp and CrestApps.OrchardCore.AI.Mcp.Resources.Sftp, which extend the MCP Server feature. Covers FtpConnectionMetadata and SftpConnectionMetadata fields, the ftp and sftp resource types with the path URI variable, creating resources under Model Context Protocol, Resources, the Folder a resource reads under, the SFTP host key fingerprint, the McpResource recipe step, credentials that stay with their server, IMcpResourceHandler export clearing, AddCoreAIFtpMcpResources and AddCoreAISftpMcpResources, and how these differ from the AI File Sources FTP and SFTP connectors used for document ingestion. Use this skill when requests mention MCP FTP resources, MCP SFTP resources, remote file MCP resources, FluentFTP or SSH.NET resources, or troubleshooting file-transfer MCP resources.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core MCP FTP and SFTP Resources

## Configure file-transfer MCP resources

You are an Orchard Core expert. Configure remote file content as MCP resources using
the CrestApps FTP/FTPS and SFTP modules. Use the built-in source registrations,
connection metadata, deployment-safe credential handling, and URI patterns.

### Guidelines

- Enable `CrestApps.OrchardCore.AI.Mcp.Resources.Ftp` for FTP and FTPS resources.
- Enable `CrestApps.OrchardCore.AI.Mcp.Resources.Sftp` for SSH File Transfer Protocol resources.
- Both feature IDs depend on the MCP server feature `CrestApps.OrchardCore.AI.Mcp.Server` (`McpPermissions.Feature.Server`), which is enabled automatically as a dependency. See `orchardcore-ai-mcp-server`.
- The FTP module registers the source through `AddCoreAIFtpMcpResources`; the SFTP module uses `AddCoreAISftpMcpResources`.
- `FtpConnectionMetadata` and `SftpConnectionMetadata` now come from CrestApps.Core (`CrestApps.Core.AI.Ftp.Models` and `CrestApps.Core.AI.Sftp.Models`), not from the modules' own `Models` namespaces. The resource editors derive from the shared `FtpConnectionDisplayDriverBase<T>` and `SftpConnectionDisplayDriverBase<T>` in `CrestApps.OrchardCore.AI.FileTransfer.Core`, the same connection editors the AI File Sources connectors use. Stored property names are unchanged.
- Both sources support one URI variable named `path`, which is the remote file path.
- Configure resources under **Artificial intelligence > Model context protocol > Resources** (permission `ManageMcpResources`), or with the `McpResource` recipe step.
- A client reads a resource only when it is picked on the **Exposed prompts and resources** card of the MCP server settings and its **Who may use it** rule lets the client in (see `orchardcore-ai-mcp-server`).
- The modules expose remote file content as resources. They do not provide arbitrary command execution on remote hosts.
- Install the selected package or packages in the web or startup project.
- These modules expose single remote files to MCP clients. To ingest a whole FTP or SFTP folder into an AI knowledge base, use the AI File Sources connectors instead (`orchardcore-ai-file-sources`).
- Save credentials only in protected resource metadata or, with `OrchardCore.Secrets` on, in an Orchard Core secret named in `Properties.SecretReferences` (see `orchardcore-credentials-and-secrets`), use deployment-safe secrets for imports, and do not commit private keys or passwords.

### Protocol comparison

| Source | Feature ID | URI | Port | Authentication |
|---|---|---|---|---|
| FTP/FTPS | `CrestApps.OrchardCore.AI.Mcp.Resources.Ftp` | `ftp://{itemId}/{path}` | Configured per resource | Username and password |
| SFTP | `CrestApps.OrchardCore.AI.Mcp.Resources.Sftp` | `sftp://{itemId}/{path}` | Configured per resource | Password or private key |

FTP/FTPS uses FluentFTP. SFTP uses SSH.NET. SFTP is SSH-based and is not FTP with a
different port; choose the module matching the server protocol.

### Enable both resource types

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.AI.Mcp.Server",
        "CrestApps.OrchardCore.AI.Mcp.Resources.Ftp",
        "CrestApps.OrchardCore.AI.Mcp.Resources.Sftp"
      ],
      "disable": []
    }
  ]
}
```

`CrestApps.OrchardCore.AI.Mcp.Server` is the server dependency declared by both
resource feature manifests. Resources are listed by MCP clients through `ListResources`
(static paths) or `ListResourceTemplates` (paths containing `{path}`).

### FTP and FTPS resources

The FTP source is displayed as **FTP/FTPS** and supports `ftp://` resource URIs.
`FtpConnectionMetadata` contains:

| Property | Purpose |
|---|---|
| `Host` | FTP server hostname or IP address. |
| `RootPath` | **Folder** the resource reads under, such as `/public/reports`. A request can't leave it. Empty is the server's root, so set one on every resource. |
| `Port` | Optional port, normally 21 or 990 for implicit FTPS. |
| `Username` | FTP username. |
| `Password` | Protected password. |
| `EncryptionMode` | `Explicit` or `Implicit`. `None` and `Auto` are refused for a connection with a username, because the password could be sent unencrypted, unless the host sets `FtpOptions.AllowUnencrypted`. |
| `DataConnectionType` | Passive or active data-mode selection such as `AutoPassive`, `PASV`, `EPSV`, or `AutoActive`. |
| `ValidateAnyCertificate` | Accepts any TLS certificate when true. Refused unless the host sets `FtpOptions.AllowAnyCertificate`. |
| `ConnectTimeout` | Optional connect timeout in seconds. |
| `ReadTimeout` | Optional read timeout in seconds. |
| `RetryAttempts` | Optional retry count. |
| `MaxResourceBytes` | Most bytes one read downloads, 5 MB when not set. Set by a recipe only. |

Prefer explicit or implicit FTPS over plaintext FTP. Set `ValidateAnyCertificate` to
false in production unless there is a deliberately managed certificate-validation
exception.

### SFTP resources

The SFTP source is displayed as **SFTP** and supports `sftp://` resource URIs.
`SftpConnectionMetadata` contains:

| Property | Purpose |
|---|---|
| `Host` | SFTP server hostname or IP address. |
| `HostKeyFingerprint` | **Host key fingerprint**, required, such as `SHA256:...`. The site connects only to a server that shows this key. Separate several with commas while a key changes. |
| `RootPath` | **Folder** the resource reads under, as for FTP. |
| `Port` | Optional SSH port, normally 22. |
| `Username` | SSH username. |
| `Password` | Protected password authentication value. |
| `PrivateKey` | Protected private-key content. |
| `Passphrase` | Protected private-key passphrase. |
| `ProxyType` | `None`, `Socks4`, `Socks5`, or `Http`. |
| `ProxyHost` and `ProxyPort` | Optional proxy endpoint. |
| `ProxyUsername` and `ProxyPassword` | Optional protected proxy credentials. |
| `ConnectionTimeout` | Optional timeout in seconds. |
| `KeepAliveInterval` | Optional SSH keep-alive interval in seconds. |
| `MaxResourceBytes` | Most bytes one read downloads, 5 MB when not set. Set by a recipe only. |

Get the fingerprint with the command below, and compare it with the one the server's owner gives you:

```bash
ssh-keyscan -p 22 sftp.example.com | ssh-keygen -lf -
```

Prefer a restricted, passphrase-protected private key over password authentication
when the remote server supports it. Grant the remote identity read access only to
approved resource paths.

### Create an FTP resource recipe

```json
{
  "steps": [
    {
      "name": "McpResource",
      "Resources": [
        {
          "Source": "ftp",
          "DisplayText": "Remote configuration files",
          "Resource": {
            "Uri": "{path}",
            "Name": "remote-configuration",
            "Description": "Reads an approved file from the configuration FTP server",
            "MimeType": "application/json"
          },
          "Properties": {
            "FtpConnectionMetadata": {
              "Host": "ftp.example.com",
              "Port": 21,
              "Username": "reader",
              "EncryptionMode": "Explicit",
              "RootPath": "/public/configuration"
            },
            "SecretReferences": { "Names": { "Password": "ConfigurationFtp.Password" } }
          }
        }
      ]
    }
  ]
}
```

`Resource.Uri` takes the path portion, which the import expands to `ftp://{itemId}/{path}`;
a full `ftp://` URI is also accepted as-is. The item ID identifies the Orchard Core MCP
resource. Clients read a file with a concrete URI such as `ftp://{itemId}/config/settings.json`,
and the remainder after the item ID becomes the `path` variable.

Use the `{path}` template. The FTP and SFTP handlers read only the `path` variable, so a
static path (no placeholder) reaches the handler with an empty path, and a literal prefix
such as `config/{path}` is matched but not sent to the server. The handler rejects `.` and
`..` segments and reads `{path}` under `RootPath`, or from the server root when it is empty. Restrict
what can be read with the folder and with the remote account's permissions.

The step imports `Properties` too, while the FTP or SFTP feature is on:

- Give credentials in clear text (they are encrypted on import) or, better, name an Orchard Core
  secret in `SecretReferences`. Encrypted text from an export is not accepted.
- `FtpConnectionMetadata` without a `Host` changes only the settings it brings. With a `Host` it
  replaces the others, and only a credential it leaves out is kept.
- A step that moves the resource to another host or port (or, for SFTP, another proxy) must bring the
  credential or name its secret again. The stored one is removed, and the log says so.

### Create an SFTP resource recipe

```json
{
  "steps": [
    {
      "name": "McpResource",
      "Resources": [
        {
          "Source": "sftp",
          "DisplayText": "Remote application logs",
          "Resource": {
            "Uri": "{path}",
            "Name": "remote-application-log",
            "Description": "Reads an approved log file from the SFTP server",
            "MimeType": "text/plain"
          },
          "Properties": {
            "SftpConnectionMetadata": {
              "Host": "sftp.example.com",
              "Port": 22,
              "HostKeyFingerprint": "SHA256:...",
              "Username": "reader",
              "RootPath": "/public/logs"
            },
            "SecretReferences": { "Names": { "Password": "LogsSftp.Password" } }
          }
        }
      ]
    }
  ]
}
```

A resource imported without `HostKeyFingerprint` never connects. A PEM private key can't use a secret,
so enter it in the resource editor after the import, and never include key material, passphrases, or
passwords in recipes kept in source control.

### Registration and export behavior

Each module adds an editor display driver for `McpResource` and an
`IMcpResourceHandler`:

| Handler | Export behavior |
|---|---|
| `FtpMcpResourceHandler` | Clears `FtpConnectionMetadata.Password`. |
| `SftpMcpResourceHandler` | Clears password, private key, passphrase, and proxy password. |

The platform protects credentials at rest through Data Protection. Export clearing is
defense in depth, not a substitute for secret-management procedures. Imported
resources need credentials re-entered or injected through an approved secure channel.

### Credentials stay with their server

In the editor, changing the host or the port asks for the password or key again. So does weaker encryption or
accepting any certificate for FTP, and a new fingerprint or proxy for SFTP. Keeping an Orchard Core secret for another
server needs the **View secrets** permission.

### Resource flow

1. An administrator creates an MCP resource with source `ftp` or `sftp`.
2. The selected module provides the source definition and connection editor.
3. An MCP client resolves a resource URI and supplies its `path` variable.
4. FluentFTP or SSH.NET authenticates to the configured server and reads file content.
5. The resource response carries detected MIME type based on file extension.

Keep resource names, descriptions, and allowed remote paths narrowly focused. An MCP
resource may expose content to AI clients, so it must not point at credentials,
unfiltered logs, or tenant data outside the intended authorization boundary.

### Troubleshooting

| Symptom | Check |
|---|---|
| FTP or SFTP is not an available source | Confirm the exact feature ID, MCP server dependency, deployed package, and tenant feature state. |
| Resource cannot connect | Check host, port, DNS, firewall, outbound network access, and protocol selection. |
| FTPS certificate error | Use a trusted certificate and correct encryption mode. Do not broadly enable `ValidateAnyCertificate` in production. |
| SFTP key authentication fails | Verify key format, key authorization on the server, passphrase, username, and permissions on the server-side `.ssh` files. |
| Recipe import has blank credentials | Expected behavior. Export handlers deliberately clear sensitive values. Set them securely after import, or use secrets. |
| FTP connection is refused before it connects | It has a username but no `Explicit` or `Implicit` encryption, or it accepts any certificate, which the host doesn't allow. |
| SFTP connection is refused | `HostKeyFingerprint` is missing or the server shows another key. |
| Password asked again after an edit | The host, port, encryption, fingerprint or proxy changed. |
| Resource reads the wrong file | Verify the `ftp://` or `sftp://` URI item ID and normalized remote `path` variable. |
| Connection drops on long reads | Tune timeouts, retry attempts for FTP, or SFTP keep-alive settings after verifying the server policy. |

### Security checklist

- Prefer SFTP or FTPS over plaintext FTP.
- Use least-privilege remote accounts restricted to explicit read-only directories.
- Use host key and certificate validation in production.
- Keep passwords, private keys, passphrases, and proxy credentials out of recipes, logs, and source control.
- Set a **Folder** on every resource.
- Limit who may read a resource with its **Who may use it** rule, and validate the data classification of every exposed path.
