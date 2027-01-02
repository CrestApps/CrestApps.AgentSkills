# CrestApps.AgentSkills.Mcp.OrchardCore

Runtime NuGet package that serves the Orchard Core skills from an MCP server with the [MCP Skills extension](https://modelcontextprotocol.io/extensions/skills/overview) (SEP-2640). Each skill is served as it is written, with all of its files.

## What it includes

This package bundles both Orchard Core skill roots:

- `orchardcore/` for framework-only Orchard Core skills
- `crestapps-orchardcore/` for CrestApps OrchardCore module skills

It does **not** bundle `crestapps-core/`.

## Install

```bash
dotnet add package CrestApps.AgentSkills.Mcp.OrchardCore
```

## Usage

```csharp
builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .AddOrchardCoreSkills();
```

Every skill is listed. Some clients show only part of a long list; for example, [Claude](https://claude.com/docs/connectors/building/skills) shows at most 100 skills for each server. For this reason, the skills for the most common Orchard Core work (`OrchardCoreSkillDefaults.FirstSkills`) come first. The `orchardcore-skill-index` skill follows them and names all the others.

To change the order, or to serve only some skills:

```csharp
.AddOrchardCoreSkills(options =>
{
    options.IncludeSkill = name => name != "orchardcore-twitter";
    options.ListFirst = name => name.StartsWith("orchardcore-ai", StringComparison.Ordinal);
});
```

See [`CrestApps.AgentSkills.Mcp`](../CrestApps.AgentSkills.Mcp/README.md#options) for all options.

If your users also install the `orchardcore` or `crestapps-orchardcore` plugin, they can see each skill twice.

## Upgrade from 1.x

- Replace `services.AddOrchardCoreAgentSkillServices()` with `AddOrchardCoreSkills()` on the MCP server builder. This also applies to hosts that use the CrestApps MCP server handlers.
- Replace `OrchardCoreSkillOptions` with `AgentSkillOptions`.
- This package no longer depends on `CrestApps.Core.AI.Mcp`.
- See [Upgrade from 1.x](../CrestApps.AgentSkills.Mcp/README.md#upgrade-from-1x) for the changes that clients see.

## How it works

1. The package packs skills under `skills/` in the `.nupkg`.
2. A `buildTransitive` MSBuild targets file copies those files into the consuming application's build output and publish output at `.agents/skills/`.
3. `AddOrchardCoreSkills()` reads the skills from `<AppContext.BaseDirectory>/.agents/skills` by default. The files are read once per process, so the tenants of an application share one copy.
4. MCP clients find the skills with `skills/list` and read their files with `resources/read`.

Skills are delivered with `buildTransitive` rather than NuGet `contentFiles` on purpose. NuGet only applies `contentFiles` to direct package references, so any module that wraps this package would ship without skills. `buildTransitive` assets flow through transitive package references, so applications get the skills no matter how deep this package sits in the dependency graph.

To supply your own skills directory instead of the packaged one, set the `IncludeCrestAppsAgentSkills` MSBuild property to `false`:

```xml
<PropertyGroup>
  <IncludeCrestAppsAgentSkills>false</IncludeCrestAppsAgentSkills>
</PropertyGroup>
```

## Companion package

Use [`CrestApps.AgentSkills.OrchardCore`](../CrestApps.AgentSkills.OrchardCore/README.md) when you also want design-time copying into `.agents/skills/`.

## License

This project is licensed under the [MIT License](../../LICENSE).
