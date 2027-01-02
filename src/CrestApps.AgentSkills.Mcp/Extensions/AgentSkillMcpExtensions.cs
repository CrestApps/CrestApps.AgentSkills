using CrestApps.AgentSkills.Mcp.Services;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Extensions.Skills;
using ModelContextProtocol.Server;

namespace CrestApps.AgentSkills.Mcp.Extensions;

/// <summary>
/// Extension methods for serving Agent Skills from an MCP server.
/// </summary>
public static class AgentSkillMcpExtensions
{
    private const string DefaultSkillsRelativePath = ".agents/skills";

    /// <summary>
    /// Serves the Agent Skills in the default skills directory with the MCP Skills extension
    /// (<c>io.modelcontextprotocol/skills</c>).
    /// </summary>
    /// <param name="builder">The MCP server builder.</param>
    /// <returns>The builder for chaining.</returns>
    public static IMcpServerBuilder AddAgentSkills(this IMcpServerBuilder builder)
    {
        return builder.AddAgentSkills(_ => { });
    }

    /// <summary>
    /// Serves Agent Skills with the MCP Skills extension (<c>io.modelcontextprotocol/skills</c>).
    /// Every file of a skill is served as written, at <c>skill://&lt;skill-name&gt;/&lt;file-path&gt;</c>.
    /// The files are read once per process, when this method is called.
    /// A skills directory that does not exist adds no skills.
    /// </summary>
    /// <param name="builder">The MCP server builder.</param>
    /// <param name="configure">A delegate to configure the skill options.</param>
    /// <returns>The builder for chaining.</returns>
    /// <exception cref="InvalidDataException">A skill is not valid.</exception>
    public static IMcpServerBuilder AddAgentSkills(
        this IMcpServerBuilder builder,
        Action<AgentSkillOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new AgentSkillOptions();
        configure(options);

        var skillsPath = options.Path
            ?? Path.Combine(AppContext.BaseDirectory, DefaultSkillsRelativePath);

        var packages = AgentSkillPackageLoader.Load(skillsPath, options.IncludeSkill).ToList();

        if (packages.Count == 0)
        {
            return builder;
        }

        if (options.ListFirst is not null)
        {
            // The server lists the skills in registration order.
            var first = packages.Where(package => options.ListFirst(package.Skill.ProtocolSkill!.Name!)).ToList();
            var others = packages.Except(first).ToList();

            if (others.Count > 0 && options.IndexSkillName is not null)
            {
                first.Add(AgentSkillPackageLoader.CreateIndex(
                    options.IndexSkillName, options.IndexSkillDescription, others));
            }

            packages = [.. first, .. others];
        }

        builder.WithSkills(packages.Select(package => package.Skill));

        // Add the files to the server's resource collection instead of registering them in the
        // service container. A host that lists the McpServerResource services in its own
        // resources/list handler would otherwise return every file twice.
        var resources = packages
            .SelectMany(package => package.Resources)
            .ToDictionary(resource => resource.ProtocolResource!.Uri, StringComparer.Ordinal);

        builder.Services.Configure<McpServerOptions>(server =>
        {
            server.ResourceCollection ??= [];

            foreach (var resource in resources.Values)
            {
                server.ResourceCollection.TryAdd(resource);
            }
        });

        // A host can empty the resource collection to control what resources/list returns, as the
        // CrestApps MCP server does. The files of a listed skill must stay readable there too.
        builder.WithRequestFilters(filters => filters.AddReadResourceFilter(next => (request, cancellationToken) =>
            request.MatchedPrimitive is null
                && request.Params?.Uri is { } uri
                && resources.TryGetValue(uri, out var resource)
                    ? resource.ReadAsync(request, cancellationToken)
                    : next(request, cancellationToken)));

        return builder;
    }
}
