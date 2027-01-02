# CrestApps.AgentSkills.Mcp

Serves [Agent Skills](https://agentskills.io/specification) from any .NET MCP server with the [MCP Skills extension](https://modelcontextprotocol.io/extensions/skills/overview) (SEP-2640). Each skill directory is served as it is written, with all of its files. Built on the [MCP C# SDK](https://github.com/modelcontextprotocol/csharp-sdk).

For Orchard Core skills, use [`CrestApps.AgentSkills.Mcp.OrchardCore`](../CrestApps.AgentSkills.Mcp.OrchardCore/README.md). It builds on this package and includes the skills.

## Install

```bash
dotnet add package CrestApps.AgentSkills.Mcp
```

## Usage

```csharp
builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .AddAgentSkills();
```

By default, skills are read from `.agents/skills` in the application output directory. To use another directory:

```csharp
.AddAgentSkills(options => options.Path = "./my-skills");
```

You can call `AddAgentSkills` more than once to serve several directories.

## Skill directories

Each immediate subdirectory that contains a `SKILL.md` file is one skill. Every other file in the directory is part of the skill, at any depth and of any type:

```text
.agents/skills/
  my-skill/
    SKILL.md
    references/
      example.md
      schemas/
        step.schema.json
```

`SKILL.md` starts with YAML front matter. `name` and `description` are required, and `name` must match the directory name:

```markdown
---
name: my-skill
description: What this skill does and when to use it.
---

# My skill
```

A skill that is not valid stops the application at startup with an error that names its directory. A skills directory that does not exist adds no skills.

The files are read once per process. Restart the application to serve changed files.

## What clients receive

| MCP method | Result |
|---|---|
| `skills/list` | Every skill, with its full front matter and the URI, size, and SHA-256 digest of each file |
| `skills/get` | The same entry for one skill |
| `resources/read` | One file, as written, at `skill://<skill-name>/<file-path>` |

Clients without support for the Skills extension see the files as normal MCP resources.

## Options

| Option | Purpose |
|---|---|
| `Path` | The skills directory |
| `IncludeSkill` | Selects the skills to serve, by directory name. Other skills are not available to clients |
| `ListFirst` | Selects the skills to put first in the list, by name |
| `IndexSkillName` | Adds a generated skill after the first ones that names all the others |
| `IndexSkillDescription` | The description of the index skill |

Some clients limit what they read from one server. For example, [Claude](https://claude.com/docs/connectors/building/skills) shows at most 100 skills and reads a list of at most 512 KiB. If you serve more, use `ListFirst` and `IndexSkillName`, or serve fewer skills with `IncludeSkill`. The Skills extension recommends at most 512 files and 16 MiB for each skill.

## Upgrade from 1.x

Version 2.0 replaces the prompts and resources of version 1.x with the Skills extension.

| 1.x | 2.0 |
|---|---|
| Skills as MCP prompts | Removed. Clients load skills through the Skills extension |
| `skills://` URIs | `skill://` URIs |
| `SKILL.md` served without its front matter | Served as written |
| Only `references/*.md` files served | Every file served |
| `SKILL.yaml` and `SKILL.yml` | Removed. Use `SKILL.md` |
| The `mcp` front-matter key and `DefaultMcpChannel` | Removed |
| `AddAgentSkillServices()`, `IAgentSkillFilesStore`, `IMcpPromptProvider`, `IMcpResourceProvider`, and the parsers | Removed. Call `AddAgentSkills()` on the MCP server builder |
| Invalid skills skipped with a log entry | Invalid skills stop the application at startup |

Stay on version 1.4.x if your clients need the prompts.

## Requirements

- .NET 11
- The same version of every `ModelContextProtocol` package. `ModelContextProtocol.Extensions.Skills` is experimental and accepts only its own version of the SDK.

## License

This project is licensed under the [MIT License](../../LICENSE).
