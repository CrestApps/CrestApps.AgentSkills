using System.Collections.Frozen;

namespace CrestApps.OrchardCore.AgentSkills.Mcp;

/// <summary>
/// The default order of the skill list of an Orchard Core MCP server.
/// Every skill is listed. Some clients show only part of a long list (Claude shows at most 100 skills for each server),
/// so the skills for the most common Orchard Core work come first, followed by an index skill that names the others.
/// </summary>
public static class OrchardCoreSkillDefaults
{
    /// <summary>
    /// The name of the generated skill that names the skills that are not listed first.
    /// </summary>
    public const string IndexSkillName = "orchardcore-skill-index";

    /// <summary>
    /// The description of the generated index skill.
    /// </summary>
    public const string IndexSkillDescription =
        "Names more Orchard Core and CrestApps skills that this server provides. " +
        "Use this skill when no other skill you can see fits an Orchard Core task, for example work on commerce, payments, invoicing, " +
        "subscriptions, bookings, contact center, omnichannel messaging, telephony, workforce, learning, tickets, reports, " +
        "webhooks, AI documents, AI memory, passkeys, rate limits, reverse proxies, SMS, or a specific cloud or identity provider.";

    /// <summary>
    /// Gets the names of the skills that come first in <c>skills/list</c> by default.
    /// </summary>
    public static IReadOnlySet<string> FirstSkills { get; } = FrozenSet.ToFrozenSet(
    [
        "orchardcore-admin",
        "orchardcore-admin-dashboard",
        "orchardcore-admin-edit-views",
        "orchardcore-admin-lists",
        "orchardcore-admin-menu",
        "orchardcore-ai",
        "orchardcore-ai-agent",
        "orchardcore-ai-chat",
        "orchardcore-ai-connections",
        "orchardcore-ai-data-sources",
        "orchardcore-ai-mcp",
        "orchardcore-ai-mcp-server",
        "orchardcore-ai-profile-builder",
        "orchardcore-ai-tools",
        "orchardcore-ai-workflows",
        "orchardcore-alias",
        "orchardcore-audit-trail",
        "orchardcore-auto-setup",
        "orchardcore-autoroute",
        "orchardcore-azure-key-vault",
        "orchardcore-azure-media",
        "orchardcore-background-tasks",
        "orchardcore-caching",
        "orchardcore-configuration",
        "orchardcore-content-definition-handlers",
        "orchardcore-content-fields",
        "orchardcore-content-items",
        "orchardcore-content-localization",
        "orchardcore-content-parts",
        "orchardcore-content-queries",
        "orchardcore-content-relationships",
        "orchardcore-content-types",
        "orchardcore-contents-api",
        "orchardcore-custom-settings",
        "orchardcore-data",
        "orchardcore-data-localization",
        "orchardcore-data-migrations",
        "orchardcore-data-pipelines",
        "orchardcore-data-sources",
        "orchardcore-deferred-tasks",
        "orchardcore-deployments",
        "orchardcore-diagnostics",
        "orchardcore-display-management",
        "orchardcore-docker",
        "orchardcore-elasticsearch",
        "orchardcore-email",
        "orchardcore-features",
        "orchardcore-flow-bagpart",
        "orchardcore-forms",
        "orchardcore-graphql",
        "orchardcore-health-checks",
        "orchardcore-html",
        "orchardcore-indexing",
        "orchardcore-jobs",
        "orchardcore-layers",
        "orchardcore-liquid",
        "orchardcore-lists",
        "orchardcore-localization",
        "orchardcore-lucene",
        "orchardcore-markdown",
        "orchardcore-media",
        "orchardcore-menus",
        "orchardcore-microsoft-auth",
        "orchardcore-module-creator",
        "orchardcore-modules",
        "orchardcore-navigation",
        "orchardcore-notifications",
        "orchardcore-openid",
        "orchardcore-permission-providers",
        "orchardcore-placement",
        "orchardcore-razor",
        "orchardcore-recipes",
        "orchardcore-redis",
        "orchardcore-resources",
        "orchardcore-scripting",
        "orchardcore-search-indexing",
        "orchardcore-secrets",
        "orchardcore-security",
        "orchardcore-seo",
        "orchardcore-setup",
        "orchardcore-shape-discovery",
        "orchardcore-shapes",
        "orchardcore-shortcodes",
        "orchardcore-site-settings",
        "orchardcore-sitemaps",
        "orchardcore-startup-code",
        "orchardcore-taxonomies",
        "orchardcore-templates",
        "orchardcore-tenants",
        "orchardcore-tester",
        "orchardcore-theme-creator",
        "orchardcore-theming",
        "orchardcore-unit-test",
        "orchardcore-url-rewriting",
        "orchardcore-users-roles",
        "orchardcore-widgets",
        "orchardcore-workflows",
        "orchardcore-yessql-indexes",
    ], StringComparer.Ordinal);
}
