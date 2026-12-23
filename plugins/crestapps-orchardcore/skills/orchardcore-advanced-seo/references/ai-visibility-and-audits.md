# AI Visibility, Audits and IndexNow

Everything here is part of the one Advanced SEO feature (`CrestApps.OrchardCore.Seo`). llms.txt, Markdown pages, AI crawler rules and IndexNow are off, or write nothing, until you turn them on.

## Settings

```json
{
  "steps": [
    {
      "name": "Settings",
      "LlmsTxtSettings": {
        "Enabled": true,
        "FullEnabled": false,
        "MarkdownPagesEnabled": true,
        "AdvertiseMarkdown": true,
        "Summary": "Guides and news about gardening.",
        "ContentTypes": [ "Article" ],
        "ItemsPerType": 25
      },
      "AICrawlerSettings": {
        "SearchPolicy": "Allow",
        "UserFetchPolicy": "Allow",
        "TrainingPolicy": "Disallow",
        "Overrides": { "GPTBot": "Disallow" }
      },
      "SeoAuditSettings": {
        "AuditOnPublish": true,
        "ReauditDays": 7,
        "PagesPerRun": 20,
        "ContentTypes": [ "Article", "Page" ],
        "DisabledChecks": [],
        "MinimumWords": 300
      },
      "IndexNowSettings": { "Enabled": true, "Endpoint": "https://api.indexnow.org/indexnow" }
    }
  ]
}
```

The `Settings` step replaces each object, so list every value you want to keep. The deployment steps are **llms.txt settings**, **AI crawler settings**, **SEO audit settings** and **IndexNow settings**, next to **Structured data settings**.

## llms.txt and Markdown pages

| Address | Serves |
|---|---|
| `/llms.txt` | Title, summary, key links and the newest pages of the chosen content types |
| `/llms-full.txt` | The same with each page's Markdown, capped by `FullMaxItems` (200) and `FullMaxKilobytes` (2,048) |
| `/{path}.md`, `/index.md` | A page as Markdown with YAML front matter. A request whose `Accept` prefers `text/markdown` gets it at the page's own URL. Needs Autoroute |

- A physical `llms.txt` in the tenant's static files wins, as with `robots.txt`.
- `ISeoContentVisibility` decides what is offered: published, visible to anonymous visitors, no `noindex`, not excluded from sitemaps, and without **Do not offer this page to AI agents**. Audits and IndexNow use it too.
- The files are cached (`CacheMinutes`, 60) and rebuilt when content or the settings change.

Add your own section:

```csharp
internal sealed class CoursesLlmsTxtSectionProvider : ILlmsTxtSectionProvider
{
    public Task ContributeAsync(LlmsTxtBuildContext context)
    {
        var section = context.Document.GetOrAddSection("courses", "Courses", order: 20);

        section.Links.Add(new LlmsTxtLink
        {
            Title = "Gardening for beginners",
            Url = context.ToAbsoluteUrl("/courses/beginners"),
            Notes = "A free course in six lessons",
        });

        return Task.CompletedTask;
    }
}

// In a startup marked [RequireFeatures("CrestApps.OrchardCore.Seo")]:
services.AddScoped<ILlmsTxtSectionProvider, CoursesLlmsTxtSectionProvider>();
```

`IContentMarkdownProvider` gives the Markdown of your content items instead of converting their HTML.

## AI crawler rules

With `OrchardCore.Seo` on, the **AI crawlers** card sits on Orchard Core's **Robots** settings page (not on the Advanced SEO page). Crawlers are grouped as AI search (`OAI-SearchBot`), fetches a user asked for (`ChatGPT-User`), training (`GPTBot`) and AI use tokens (`Google-Extended`); each group gets **No rule**, **Allow** or **Disallow**, and a crawler can have its own override.

- A crawler with a group of its own ignores `User-agent: *`, so an allowed crawler gets the admin path and the `Allow` and `Disallow` rules of the `*` group copied. `Disallow: /` is not copied.
- A physical `robots.txt` wins over all of it.
- Modules add crawlers to `AICrawlerOptions.Crawlers`; administrators add others in `AICrawlerSettings.CustomCrawlers`.
- Add a module's own rules with Orchard Core's `IRobotsHandler`. Allowed AI crawlers follow them too. `IRobotsProvider` is obsolete, and its rules don't reach the AI crawlers' groups.

```csharp
internal sealed class MembersRobotsHandler : IRobotsHandler
{
    public Task BuildAsync(RobotsBuilder builder)
    {
        builder.ForAllUserAgents().Disallow("/members");

        return Task.CompletedTask;
    }
}

// In a startup marked [RequireFeatures("OrchardCore.Seo")]:
services.AddTransient<IRobotsHandler, MembersRobotsHandler>();
```

## Page audits and scores

The audit opens each published page as a crawler does, runs about forty checks and scores it from 0 to 100 on five lenses: SEO (search ranking), AEO (direct answers), GEO (cited by AI answers), AIO (AI Overviews) and LLMO (understood by AI models). A failed critical check caps a lens at 40. Grades are A from 90, B from 75, C from 60, D from 40, F below. Readability is measured for English only.

- Audits run a few minutes after a page is published and in the **SEO page audits** background task (every five minutes, `PagesPerRun` pages) for pages older than `ReauditDays`. To stop background audits, disable that task.
- **Content > SEO > Overview** has averages, common issues and **Audit all pages**; **Pages** lists audited pages; a page's report has **Audit now**. The content editor's **SEO** tab shows the latest scores.
- Attach the **Search Optimization** part (`SearchOptimizationPart`) to a content type for `FocusKeyphrase`, `RelatedKeyphrases`, `TargetQuestions`, `Cornerstone`, `ExcludeFromAI` and `ExcludeFromAudits`. The checks read only the focus keyphrase, the questions and the cornerstone flag.

### A custom check

```csharp
internal sealed class ContactLinkCheck : ISeoCheck
{
    internal readonly IStringLocalizer S;

    public ContactLinkCheck(IStringLocalizer<ContactLinkCheck> stringLocalizer)
    {
        S = stringLocalizer;
    }

    // Permanent: administrators turn a check off by it.
    public string Id => "contoso.contact-link";

    public SeoCheckCategory Category => SeoCheckCategory.Content;

    public SeoLens Lenses => SeoLens.Seo;

    public SeoCheckSeverity Severity => SeoCheckSeverity.Minor;

    public string Source => "Contoso content guidelines";

    public LocalizedString Title => S["The page links to the contact page"];

    public ValueTask<SeoCheckResult> EvaluateAsync(SeoAuditContext context)
        => ValueTask.FromResult(context.Page.Links.Any(link => link.Url?.EndsWith("/contact", StringComparison.OrdinalIgnoreCase) == true)
            ? SeoCheckResult.Pass(S["The page links to the contact page."])
            : SeoCheckResult.Warn(S["The page has no link to the contact page."], S["Add a link to the contact page."]));
}

// services.AddSeoCheck<ContactLinkCheck>();
```

## IndexNow

IndexNow sends the address of each public page that is published, unpublished or removed to Bing, Yandex, Naver, Seznam and others. Google doesn't take part. The key is public and served at `/{key}.txt`. Nothing is sent while the site's base URL isn't a public address, and a failed send is logged and not retried.

## Troubleshooting

- **`/llms.txt` answers 404**: turn it on (`Enabled`) in the **llms.txt** tab.
- **A page is missing from llms.txt**: its type isn't in `ContentTypes`, anonymous visitors can't view it, or it is excluded by `noindex`, the sitemap or the Search Optimization part.
- **No AI crawler rules in `robots.txt`**: `OrchardCore.Seo` is off, no policy is chosen, or a physical `robots.txt` exists.
- **The SEO Expert or its tools are missing**: enable `CrestApps.OrchardCore.AI.Agent`.
- **A score didn't change after an edit**: the audit reads the published page. Publish, then **Audit now**.
