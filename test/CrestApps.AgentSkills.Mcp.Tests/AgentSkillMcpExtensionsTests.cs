using System.IO.Pipelines;
using CrestApps.AgentSkills.Mcp.Extensions;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Extensions.Skills;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Xunit;

namespace CrestApps.AgentSkills.Mcp.Tests;

/// <summary>
/// Tests the served skills through a real MCP client connected to an in-memory server.
/// </summary>
public sealed class AgentSkillMcpExtensionsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("agent-skills-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task AddAgentSkills_ServesEveryFileAsWritten()
    {
        var skillFile = "---\nname: alpha\ndescription: First skill.\nlicense: MIT\n---\n\n# Alpha\n";
        WriteFile("alpha/SKILL.md", skillFile);
        WriteFile("alpha/references/guide.md", "# Guide\n");
        WriteFile("alpha/references/schemas/step.json", "{ \"type\": \"object\" }\n");

        await using var session = await ConnectAsync(builder => builder.AddAgentSkills(options => options.Path = _root));

        Assert.True(session.Client.ServerCapabilities.SupportsSkills());

        var skill = Assert.Single(await session.ListSkillsAsync());

        Assert.Equal("skill://alpha/SKILL.md", skill.Uri);
        Assert.Equal("MIT", (string?)skill.Frontmatter["license"]);
        Assert.Equal(
            [
                "skill://alpha/SKILL.md",
                "skill://alpha/references/guide.md",
                "skill://alpha/references/schemas/step.json",
            ],
            skill.Resources.Entries!.Select(file => file.Uri));

        // These reads check the size and the digest of each file.
        Assert.Equal(skillFile, await session.ReadAsync(skill, skill.Uri));
        Assert.Equal(
            "{ \"type\": \"object\" }\n",
            await session.ReadAsync(skill, "skill://alpha/references/schemas/step.json"));
    }

    [Fact]
    public async Task IncludeSkill_LeavesOtherSkillsUnavailable()
    {
        WriteSkill("alpha");
        WriteSkill("beta");

        await using var session = await ConnectAsync(builder => builder.AddAgentSkills(options =>
        {
            options.Path = _root;
            options.IncludeSkill = name => name == "alpha";
        }));

        Assert.Equal("alpha", Assert.Single(await session.ListSkillsAsync()).Name);
        await Assert.ThrowsAsync<McpProtocolException>(() => session.GetSkillAsync("skill://beta/SKILL.md"));
    }

    [Fact]
    public async Task ListFirst_ListsEverySkill_WithTheSelectedSkillsAndTheIndexFirst()
    {
        WriteSkill("alpha");
        WriteSkill("beta");

        await using var session = await ConnectAsync(builder => builder.AddAgentSkills(options =>
        {
            options.Path = _root;
            options.ListFirst = name => name == "beta";
            options.IndexSkillName = "more-skills";
            options.IndexSkillDescription = "Use \"this\" index: it has more.";
        }));

        var skills = await session.ListSkillsAsync();

        Assert.Equal(["beta", "more-skills", "alpha"], skills.Select(skill => skill.Name));

        var index = skills.Single(skill => skill.Name == "more-skills");
        var content = await session.ReadAsync(index, index.Uri);

        Assert.Equal("Use \"this\" index: it has more.", index.Description);
        Assert.Contains("skill://alpha/SKILL.md", content);
        Assert.DoesNotContain("skill://beta/SKILL.md", content);
    }

    [Fact]
    public async Task AddAgentSkills_CalledTwice_ServesBothDirectories()
    {
        WriteSkill("first/alpha");
        WriteSkill("second/gamma");

        await using var session = await ConnectAsync(builder => builder
            .AddAgentSkills(options => options.Path = Path.Combine(_root, "first"))
            .AddAgentSkills(options => options.Path = Path.Combine(_root, "second")));

        Assert.Equal(["alpha", "gamma"], (await session.ListSkillsAsync()).Select(skill => skill.Name).Order());
    }

    [Fact]
    public async Task AddAgentSkills_DoesNotListFilesTwice_WhenTheHostListsResourceServices()
    {
        WriteSkill("alpha");

        // The CrestApps MCP server lists the McpServerResource services in its own handlers.
        await using var session = await ConnectAsync(builder => builder
            .WithListResourcesHandler((request, _) => ValueTask.FromResult(new ListResourcesResult
            {
                Resources = request.Services!.GetServices<McpServerResource>()
                    .Select(resource => resource.ProtocolResource!)
                    .ToList(),
            }))
            .WithReadResourceHandler((request, _) => throw new McpException($"Unknown resource '{request.Params!.Uri}'."))
            .AddAgentSkills(options => options.Path = _root));

        var resources = await session.Client.ListResourcesAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("skill://alpha/SKILL.md", Assert.Single(resources).Uri);

        var skill = await session.GetSkillAsync("skill://alpha/SKILL.md");

        Assert.Contains("# alpha", await session.ReadAsync(skill, skill.Uri));
    }

    [Fact]
    public async Task AddAgentSkills_ServesTheFiles_WhenTheHostEmptiesTheResourceCollection()
    {
        WriteSkill("alpha");

        // The CrestApps MCP server drops the collection, so only its own handlers decide what is listed.
        await using var session = await ConnectAsync(builder =>
        {
            builder
                .WithListResourcesHandler((_, _) => ValueTask.FromResult(new ListResourcesResult()))
                .WithReadResourceHandler((request, _) => throw new McpException($"Unknown resource '{request.Params!.Uri}'."))
                .AddAgentSkills(options => options.Path = _root);
            builder.Services.PostConfigure<McpServerOptions>(server => server.ResourceCollection = null);
        });

        var skill = Assert.Single(await session.ListSkillsAsync());

        Assert.Contains("# alpha", await session.ReadAsync(skill, skill.Uri));
        Assert.Empty(await session.Client.ListResourcesAsync(cancellationToken: TestContext.Current.CancellationToken));
        await Assert.ThrowsAnyAsync<McpException>(async () => await session.Client.ReadResourceAsync(
            "skill://alpha/missing.md", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void AddAgentSkills_MissingDirectory_AddsNothing()
    {
        var services = new ServiceCollection();
        var builder = services.AddMcpServer();
        var count = services.Count;

        builder.AddAgentSkills(options => options.Path = Path.Combine(_root, "missing"));

        Assert.Equal(count, services.Count);
    }

    [Theory]
    [InlineData("---\nname: alpha\n---\n\n# No description\n")]
    [InlineData("---\nname: other\ndescription: The name does not match the directory.\n---\n")]
    [InlineData("# No front matter\n")]
    public void AddAgentSkills_InvalidSkill_ThrowsWithItsPath(string content)
    {
        WriteFile("alpha/SKILL.md", content);

        var builder = new ServiceCollection().AddMcpServer();

        var exception = Assert.Throws<InvalidDataException>(() => builder.AddAgentSkills(options => options.Path = _root));

        Assert.Contains(Path.Combine(_root, "alpha"), exception.Message);
    }

    private void WriteSkill(string path)
    {
        var name = Path.GetFileName(path);

        WriteFile($"{path}/SKILL.md", $"---\nname: {name}\ndescription: The {name} skill.\n---\n\n# {name}\n");
    }

    private void WriteFile(string path, string content)
    {
        var fullPath = Path.Combine(_root, path);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, content);
    }

    private static async Task<Session> ConnectAsync(Action<IMcpServerBuilder> configure)
    {
        var clientToServer = new Pipe();
        var serverToClient = new Pipe();
        var services = new ServiceCollection();

        configure(services.AddMcpServer()
            .WithStreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream()));

        var provider = services.BuildServiceProvider();
        var running = provider.GetRequiredService<McpServer>().RunAsync(TestContext.Current.CancellationToken);
        var client = await McpClient.CreateAsync(
            new StreamClientTransport(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream()),
            cancellationToken: TestContext.Current.CancellationToken);

        return new Session(provider, client, running);
    }

    private sealed class Session(ServiceProvider provider, McpClient client, Task running) : IAsyncDisposable
    {
        public McpClient Client => client;

        public async Task<IList<Skill>> ListSkillsAsync()
            => await client.ListSkillsAsync(cancellationToken: TestContext.Current.CancellationToken);

        public async Task<Skill> GetSkillAsync(string uri)
            => await client.GetSkillAsync(uri, cancellationToken: TestContext.Current.CancellationToken);

        public async Task<string> ReadAsync(Skill skill, string uri)
        {
            var result = await client.ReadSkillResourceAsync(
                skill, uri, cancellationToken: TestContext.Current.CancellationToken);

            return Assert.IsType<TextResourceContents>(Assert.Single(result.Contents)).Text;
        }

        public async ValueTask DisposeAsync()
        {
            await client.DisposeAsync();
            await provider.DisposeAsync();
            await running.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }
}
