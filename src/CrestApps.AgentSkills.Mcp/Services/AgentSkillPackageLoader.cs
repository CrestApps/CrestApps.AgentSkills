using System.Collections.Concurrent;
using System.Text;
using ModelContextProtocol.Extensions.Skills;

namespace CrestApps.AgentSkills.Mcp.Services;

/// <summary>
/// Loads skill directories as MCP skill packages.
/// Each directory is read once per process, so that several servers in one process
/// (for example, the tenants of an Orchard Core application) share one copy of the files.
/// </summary>
internal static class AgentSkillPackageLoader
{
    private const string SkillFileName = "SKILL.md";

    private static readonly ConcurrentDictionary<string, Lazy<McpServerSkillPackage>> _packages = new(StringComparer.Ordinal);

    /// <summary>
    /// Loads the skills found in the immediate subdirectories of the given directory, in name order.
    /// </summary>
    /// <param name="skillsPath">The path of the skills directory.</param>
    /// <param name="include">An optional filter on the skill directory name.</param>
    /// <returns>The loaded packages, or an empty list when the directory does not exist.</returns>
    /// <exception cref="InvalidDataException">A skill is not valid.</exception>
    public static IReadOnlyList<McpServerSkillPackage> Load(string skillsPath, Func<string, bool>? include)
    {
        if (!Directory.Exists(skillsPath))
        {
            return [];
        }

        return Directory.EnumerateDirectories(Path.GetFullPath(skillsPath))
            .Where(directory => File.Exists(Path.Combine(directory, SkillFileName)))
            .Where(directory => include is null || include(Path.GetFileName(directory)))
            .Order(StringComparer.Ordinal)
            .Select(directory => _packages.GetOrAdd(
                directory,
                static path => new Lazy<McpServerSkillPackage>(() => LoadSkill(path))).Value)
            .ToList();
    }

    /// <summary>
    /// Creates the skill that names skills that a client with a list limit may not show.
    /// </summary>
    /// <param name="name">The name of the index skill.</param>
    /// <param name="description">The description of the index skill, or <c>null</c> for a generic one.</param>
    /// <param name="skills">The skills to name.</param>
    /// <returns>The index skill package.</returns>
    public static McpServerSkillPackage CreateIndex(
        string name,
        string? description,
        IEnumerable<McpServerSkillPackage> skills)
    {
        description ??= "Names more skills that this server provides. Use this skill when no other skill you can see fits the task.";

        var content = new StringBuilder()
            .Append("---\n")
            .Append("name: ").Append(name).Append('\n')
            .Append("description: \"").Append(description.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\"\n")
            .Append("---\n\n")
            .Append("# More skills on this server\n\n")
            .Append("This server also provides the skills below. Some clients do not show them, because they limit the number of skills for each server.\n\n")
            .Append("1. Find the skills whose names match the task.\n")
            .Append("2. Load each one by its URI from this same server. If your client cannot load a skill by URI, read the URI as an MCP resource.\n")
            .Append("3. Resolve relative paths in a skill, such as `references/example.md`, against the directory of its `SKILL.md`.\n\n")
            .Append("## Skills\n\n");

        foreach (var package in skills)
        {
            content.Append("- `").Append(package.Skill.Id).Append("`\n");
        }

        return McpServerSkillPackage.Create([McpServerSkillFile.FromText(SkillFileName, content.ToString())]);
    }

    private static McpServerSkillPackage LoadSkill(string directory)
    {
        McpServerSkillPackage package;

        try
        {
            package = McpServerSkillPackage.CreateFromDirectory(directory);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException($"The skill in '{directory}' is not valid. {ex.Message}", ex);
        }

        var name = package.Skill.ProtocolSkill!.Name;

        if (!string.Equals(name, Path.GetFileName(directory), StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"The skill in '{directory}' is not valid. Its front-matter name '{name}' must match the directory name.");
        }

        return package;
    }
}
