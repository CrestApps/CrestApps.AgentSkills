using CrestApps.AgentSkills.Mcp;
using CrestApps.AgentSkills.Mcp.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace CrestApps.OrchardCore.AgentSkills.Mcp.Extensions;

/// <summary>
/// Extension methods for serving the Orchard Core agent skills from an MCP server.
/// Delegates to the generic <see cref="AgentSkillMcpExtensions"/> from <c>CrestApps.AgentSkills.Mcp</c>.
/// </summary>
public static class OrchardCoreSkillMcpExtensions
{
    /// <summary>
    /// Serves the Orchard Core agent skills with the MCP Skills extension.
    /// Every skill is listed. The skills in <see cref="OrchardCoreSkillDefaults.FirstSkills"/> come first.
    /// </summary>
    /// <param name="builder">The MCP server builder.</param>
    /// <returns>The builder for chaining.</returns>
    public static IMcpServerBuilder AddOrchardCoreSkills(this IMcpServerBuilder builder)
    {
        return builder.AddOrchardCoreSkills(_ => { });
    }

    /// <summary>
    /// Serves the Orchard Core agent skills with the MCP Skills extension and optional configuration.
    /// By default, the skills in <see cref="OrchardCoreSkillDefaults.FirstSkills"/> come first in the list.
    /// </summary>
    /// <param name="builder">The MCP server builder.</param>
    /// <param name="configure">A delegate to configure the skill options.</param>
    /// <returns>The builder for chaining.</returns>
    public static IMcpServerBuilder AddOrchardCoreSkills(
        this IMcpServerBuilder builder,
        Action<AgentSkillOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        return builder.AddAgentSkills(options =>
        {
            options.ListFirst = OrchardCoreSkillDefaults.FirstSkills.Contains;
            options.IndexSkillName = OrchardCoreSkillDefaults.IndexSkillName;
            options.IndexSkillDescription = OrchardCoreSkillDefaults.IndexSkillDescription;

            configure(options);
        });
    }
}
