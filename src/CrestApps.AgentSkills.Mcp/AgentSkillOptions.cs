namespace CrestApps.AgentSkills.Mcp;

/// <summary>
/// Configuration options for serving Agent Skills from an MCP server.
/// </summary>
public sealed class AgentSkillOptions
{
    /// <summary>
    /// Gets or sets the path to the skills directory. Each immediate subdirectory that contains a
    /// <c>SKILL.md</c> file is one skill.
    /// When <c>null</c>, the default path (<c>&lt;AppContext.BaseDirectory&gt;/.agents/skills</c>) is used.
    /// </summary>
    public string? Path { get; set; }

    /// <summary>
    /// Gets or sets a filter that selects the skills to serve, by skill directory name.
    /// A skill that is not included cannot be read by clients.
    /// When <c>null</c>, every skill in the directory is served.
    /// </summary>
    public Func<string, bool>? IncludeSkill { get; set; }

    /// <summary>
    /// Gets or sets a filter that selects the skills to put first in <c>skills/list</c>, by skill name.
    /// Every served skill is listed. Use this filter when the server has more skills than some clients show,
    /// so that the most useful skills come first.
    /// When <c>null</c>, the skills are listed in name order.
    /// </summary>
    public Func<string, bool>? ListFirst { get; set; }

    /// <summary>
    /// Gets or sets the name of a generated skill that names the skills that <see cref="ListFirst"/> does not select.
    /// It is listed directly after the selected skills, so that an agent can find the others
    /// when its client does not show the full list.
    /// When <c>null</c>, or when there are no other skills, no index skill is added.
    /// </summary>
    public string? IndexSkillName { get; set; }

    /// <summary>
    /// Gets or sets the description of the generated index skill. Agents use it to decide when to open the index.
    /// When <c>null</c>, a generic description is used.
    /// </summary>
    public string? IndexSkillDescription { get; set; }
}
