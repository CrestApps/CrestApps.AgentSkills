using System.Text.Json;
using CrestApps.AgentSkills.Mcp;
using CrestApps.OrchardCore.AgentSkills.Mcp.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Extensions.Skills;
using Xunit;

namespace CrestApps.OrchardCore.AgentSkills.Mcp.Tests;

/// <summary>
/// Tests the packaged Orchard Core skills, which the project reference copies to the test output.
/// </summary>
public sealed class OrchardCoreSkillMcpExtensionsTests
{
    // Claude shows at most 100 skills and reads a list of at most 512 KiB from one server.
    private const int MaxShownSkills = 100;
    private const int MaxListBytes = 512 * 1024;

    private static readonly string _skillsPath = Path.Combine(AppContext.BaseDirectory, ".agents", "skills");

    [Fact]
    public void AddOrchardCoreSkills_ListsEveryPackagedSkill_WithTheDefaultsAndTheIndexFirst()
    {
        var packaged = Directory.GetDirectories(_skillsPath).Select(path => Path.GetFileName(path)!).ToList();
        var listed = GetListedSkills(_ => { });
        var names = listed.Select(skill => skill.Name!).ToList();
        var firstCount = OrchardCoreSkillDefaults.FirstSkills.Count;

        Assert.Equal(
            packaged.Append(OrchardCoreSkillDefaults.IndexSkillName).Order(StringComparer.Ordinal),
            names.Order(StringComparer.Ordinal));

        // The defaults and the index must be in the part of the list that Claude shows.
        Assert.True(firstCount < MaxShownSkills);
        Assert.Equal(OrchardCoreSkillDefaults.FirstSkills.Order(StringComparer.Ordinal), names.Take(firstCount));
        Assert.Equal(OrchardCoreSkillDefaults.IndexSkillName, names[firstCount]);
        Assert.True(JsonSerializer.SerializeToUtf8Bytes(listed, McpJsonUtilities.DefaultOptions).Length <= MaxListBytes);
    }

    [Fact]
    public void AddOrchardCoreSkills_WithIncludeSkill_ServesOnlyTheIncludedSkills()
    {
        var listed = GetListedSkills(options => options.IncludeSkill = name => name is "orchardcore-recipes" or "orchardcore-forms");

        // There is no index skill, because the included skills are all in the first part of the list.
        Assert.Equal(["orchardcore-forms", "orchardcore-recipes"], listed.Select(skill => skill.Name));
    }

    private static List<Skill> GetListedSkills(Action<AgentSkillOptions> configure)
    {
        var services = new ServiceCollection();
        services.AddMcpServer().AddOrchardCoreSkills(configure);

        using var provider = services.BuildServiceProvider();

        return provider.GetRequiredService<IOptions<McpSkillsOptions>>().Value.SkillCollection!
            .Select(skill => skill.ProtocolSkill!)
            .ToList();
    }
}
