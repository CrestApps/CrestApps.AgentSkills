---
name: orchardcore-ai-a2a-host
description: Skill for the CrestApps Orchard Core A2A Host feature (CrestApps.OrchardCore.AI.A2A.Host), which exposes the AI profiles of type Agent an administrator picks through the Agent-to-Agent protocol. Covers the A2A host settings card (A2AHostSettings with ExposeAllAgents, Agents and KeyRoleName), who may use an agent, the /.well-known/agent-card.json discovery endpoint, A2A 1.0 agent cards that publish their endpoint in supportedInterfaces with the JSON-RPC binding, multi-agent mode versus ExposeAgentsAsSkill skill mode, A2AHostOptions configured under OrchardCore:CrestApps:AI:A2AHost (AuthenticationType OpenId, ApiKey or None, ApiKey, RequireAccessPermission), the AccessA2AHost permission, the ai-a2a-host rate-limit group, and creating Agent profiles with the AIProfile recipe step. Use this skill when requests mention Orchard Core A2A host, exposing agents to other AI apps, agent cards, supportedInterfaces, ExposeAgentsAsSkill, or troubleshooting A2A clients that cannot reach an Orchard Core agent.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core A2A Host

The A2A Host feature makes the AI profiles of type **Agent** that you pick discoverable and callable by external A2A clients, including another Orchard Core site running the A2A Client feature (`orchardcore-ai-a2a-client`).

## Guidelines

- Feature ID `CrestApps.OrchardCore.AI.A2A.Host`, in the `CrestApps.OrchardCore.AI.A2A` package (install it in the web/startup project). It depends only on `CrestApps.OrchardCore.AI`.
- **Exposure is opt-in.** Only profiles whose `Type` is `Agent` and that are picked on the **A2A host** card are exposed. Their `Name` identifies the agent and their `Description` becomes the card and skill description.
- Cards follow A2A 1.0: each card publishes its endpoint in `supportedInterfaces` (protocol binding JSON-RPC). The deprecated top-level `url` is no longer emitted.
- The discovery endpoint is always anonymous so clients can read the authentication requirements. It lists only the agents the caller may use: send the API key or token to see them all, because without credentials it shows what a visitor may use. The `/a2a` endpoint is protected by the `A2AHostPolicy` policy.
- The authentication options come from shell configuration only. Default authentication is `OpenId`.
- Use `None` only for local development.

## Enable the feature

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.AI",
        "CrestApps.OrchardCore.AI.A2A.Host"
      ],
      "disable": []
    }
  ]
}
```

## Create agent profiles

Create an AI profile with **Profile type** set to **Agent** in the admin, or import one. Bind deployments by technical name; see `orchardcore-ai` for the full profile contract.

```json
{
  "steps": [
    {
      "name": "AIProfile",
      "Profiles": [
        {
          "Name": "research-agent",
          "DisplayText": "Research Agent",
          "Description": "Researches topics and returns sourced summaries.",
          "Type": "Agent",
          "ChatDeploymentName": "research-chat",
          "Properties": {
            "AIProfileMetadata": {
              "SystemMessage": "You are a research assistant.",
              "Temperature": 0.2,
              "MaxTokens": 4096
            },
            "AgentMetadata": {
              "Availability": "OnDemand"
            }
          }
        }
      ]
    }
  ]
}
```

## Pick the agents to expose

On **Settings > Artificial intelligence**, card **A2A host** (permission `ManageA2AHostSettings`, **Manage the agents the A2A host exposes**), tick the agents. **Expose all agents** also exposes those added later, except the built-in document agents; only a user with **Access any AI tool** can change it. A recipe sets the same values:

```json
{
  "steps": [
    {
      "name": "Settings",
      "A2AHostSettings": {
        "ExposeAllAgents": false,
        "Agents": [ "research-agent" ]
      }
    }
  ]
}
```

A caller sees and runs an exposed agent only when both of these let them in:

- They may query the profile: **Query any AI profile**, or `QueryAIProfile_{profileName}`.
- The agent's **Who may use it** rule (`AIAgentAccessMetadata`). Its default needs `AccessAIAgent_{name}`, so grant that to the client's role, or change the rule. An agent for signed-in users is never offered to the settings key or to an OpenID application without a user.

Both are checked again right before each run. A client that names an agent it may not use gets the same "not found" answer as for an unknown name, and never another agent instead.

A client with the API key is a visitor, unless **The settings key acts as** on the same card (`KeyRoleName`) names a role (see "Run AI work as a role" in `orchardcore-ai-tools`). With `None`, every client is a visitor.

## Endpoints

| Endpoint | Purpose |
|---|---|
| `GET /.well-known/agent-card.json` | Discovery. A JSON array of cards in multi-agent mode, one combined card in skill mode. |
| `/a2a` | A2A JSON-RPC endpoint. |
| `/a2a?agent={agentName}` | Targets one agent in multi-agent mode. |

Messages are routed by the `agent` query parameter first, then by an `agentName` entry in the message metadata, and otherwise to the first agent the caller may use. Requests that name a `taskId` are refused, because the host keeps no tasks. The host supports streaming; task subscription and push notifications are not supported.

### Exposure modes

| Mode | Setting | Card shape |
|---|---|---|
| Multi-agent (default) | `ExposeAgentsAsSkill: false` | One card per agent; each `supportedInterfaces` entry points to `/a2a?agent={agentName}` |
| Skill | `ExposeAgentsAsSkill: true` | One card whose skills are the agents; clients route with `agentName` metadata |

A multi-agent card looks like this (trimmed):

```json
[
  {
    "name": "Research Agent",
    "description": "Researches topics and returns sourced summaries.",
    "supportedInterfaces": [
      { "url": "https://example.com/a2a?agent=research-agent", "protocolBinding": "JSONRPC" }
    ],
    "capabilities": { "streaming": true }
  }
]
```

## Configuration

```json
{
  "OrchardCore": {
    "CrestApps": {
      "AI": {
        "A2AHost": {
          "AuthenticationType": "ApiKey",
          "ApiKey": "{{A2AHostApiKey}}",
          "RequireAccessPermission": true,
          "ExposeAgentsAsSkill": false
        }
      }
    }
  }
}
```

| Setting | Default | Description |
|---|---|---|
| `AuthenticationType` | `OpenId` | `OpenId`, `ApiKey`, or `None` |
| `ApiKey` | | Key required in `ApiKey` mode. Read only from configuration. Use at least 32 random characters; a shorter key works but logs a warning |
| `RequireAccessPermission` | `true` | Authenticated callers also need `AccessA2AHost` |
| `ExposeAgentsAsSkill` | `false` | Combine all agents into one card |

The older `OrchardCore:CrestApps:A2AHost` section is still read first for backward compatibility; prefer `OrchardCore:CrestApps:AI:A2AHost`. Configuration changes need an app restart.

### Authentication on the card

| Mode | Advertised security scheme | Client sends |
|---|---|---|
| `OpenId` | `openId`, with `{host}/.well-known/openid-configuration` | `Authorization: Bearer <token>` from the Orchard Core OpenID server (`Api` scheme) |
| `ApiKey` | `apiKey` in the `Authorization` header | `Authorization: Bearer <key>` or `Authorization: ApiKey <key>` |
| `None` | none | nothing |

`AccessA2AHost` is security critical and is not granted to any role by default; grant it to the role or OpenID application that calls the host.

## Rate limit

With `OrchardCore.RateLimits` on, each caller may make 600 calls a minute to `/a2a` and the agent card, then gets `429`. Set a stricter limit with a **Group** policy for the group `ai-a2a-host` (see `orchardcore-rate-limits`). Clients that send a key or token are counted by IP address.

## Usage analytics and audit

Each run, and each refused request for an exposed agent, is recorded in the AI tool audit (`orchardcore-ai-tools`). Completions run for A2A requests are labelled with the **A2A** usage category, so they appear under that category in **AI usage analytics** (`orchardcore-ai-usage-analytics`).

## Upgrading from 2.x

- The host used to expose every agent profile. After upgrading it exposes **none** until you pick them on the **A2A host** card, and each agent's **Who may use it** rule applies too.
- Cards no longer contain the top-level `url`. Clients must read the endpoint from `supportedInterfaces`. The CrestApps A2A client already does.
- Multi-agent mode still points each interface at `/a2a?agent={agentName}`.
- Move configuration from `OrchardCore:CrestApps:A2AHost` to `OrchardCore:CrestApps:AI:A2AHost`.

## Troubleshooting

| Symptom | Check |
|---|---|
| The card array is empty | No agent is picked on the **A2A host** card, or the caller may not query the profile or pass its **Who may use it** rule. The agent card requested without credentials shows only what visitors may use. |
| "Not found" for an agent that exists | The same checks: the answer never tells that the agent exists. |
| A client reports a missing endpoint | It still reads `url`; update it to A2A 1.0 `supportedInterfaces`. |
| 401 or 403 on `/a2a` | Credentials do not match `AuthenticationType`, or the caller lacks `AccessA2AHost`. |
| Card URLs miss the tenant prefix | Card URLs are built from the request scheme and host. Verify the advertised interface URL on prefixed tenants and behind reverse proxies. |
| The wrong agent answers | Send `?agent={name}` (multi-agent) or `agentName` metadata (skill mode); otherwise the first agent the caller may use answers. |
