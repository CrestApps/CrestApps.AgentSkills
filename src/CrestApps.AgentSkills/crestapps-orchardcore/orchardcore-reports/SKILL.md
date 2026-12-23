---
name: orchardcore-reports
description: Skill for building on the CrestApps Orchard Core Reports framework (CrestApps.OrchardCore.Reports, Reports.OpenXml, Reports.Pdf). Covers coded reports with static IReport descriptors and services.AddReport, report families with IReportRunner and ReportDescriptor, ExportPermission and DefaultDateRange, ReportContext with Mode and User, ReportFilter helpers, filter display drivers and IReportFilterMetadata, ReportDocument metrics, tables, bars, charts and containers, ReportStyle cell colors, ReportColumnColorizer color rules, ReportValue.Link (new tab, mailto, tel), CSV, Excel and PDF exports with IReportExportFormat, IReportManager, scheduled report subscriptions, dashboard widgets with ReportWidgetPart and DefineReportWidgetAsync, telemetry, and upgrading 2.x reports. Use this skill when requests mention the admin Reports area, writing a report, a report filter, export format or dashboard widget, PDF exports or report subscriptions. For designed reports use orchardcore-report-builder.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Reports

You are an Orchard Core expert. Generate accurate setup, report code, filters, export formats and widgets for the CrestApps Reports framework.

The Reports module is a reusable reporting framework. It adds one admin **Reports** area and a small contract any module implements to publish a report. Every report shares the same filter form, the same renderer (metric cards, tables, bars, Chart.js charts) and the same exports (CSV built in, Excel with an add-on). Modules such as Omnichannel, Contact Center, Phone Number Verifications, Orders and Inventory contribute their reports through it.

Designed reports that people build in the browser are the **Report Builder** feature; see the `orchardcore-report-builder` skill.

### Guidelines

- Install `CrestApps.OrchardCore.Reports` (and `CrestApps.OrchardCore.Reports.OpenXml` or `CrestApps.OrchardCore.Reports.Pdf` for Excel or PDF) in the web/startup project. A module that only contributes reports references `CrestApps.OrchardCore.Reports.Abstractions`.
- Describe a report with static members and register it with `services.AddReport<TReport>()` in a startup marked `[RequireFeatures(ReportsConstants.Feature)]`.
- Read who the report runs for from `ReportContext.User`, never from the request: subscriptions and widgets run without one.
- Use hexadecimal colors in `ReportStyle` so Excel and PDF carry them.
- All recipe JSON must be wrapped in `{ "steps": [...] }`.
- All C# classes must use the `sealed` modifier, except View Models. Static `LocalizationSource` descriptor members are never serialized; mark any instance `LocalizationSource` property `[JsonIgnore]`.

## Features

| Feature ID | Name | What it adds | Depends on |
| --- | --- | --- | --- |
| `CrestApps.OrchardCore.Reports` | Reports | Admin **Reports** area, `ReportFilter` with the date range filter, renderer, CSV export | `CrestApps.OrchardCore.Resources`, `OrchardCore.Users` |
| `CrestApps.OrchardCore.Reports.OpenXml` | Reports (OpenXml) | Excel `.xlsx` export (`DocumentFormat.OpenXml`) | Reports |
| `CrestApps.OrchardCore.Reports.Pdf` | Reports (PDF) | PDF `.pdf` export laid out like the page (separate `CrestApps.OrchardCore.Reports.Pdf` package, uses `CrestApps.OrchardCore.Pdf.Core` and PdfPig) | Reports |
| `CrestApps.OrchardCore.Reports.Subscriptions` | Report Subscriptions | Emails any registered report daily, weekly or monthly (in the Reports package) | Reports, `OrchardCore.Email` |
| `CrestApps.OrchardCore.Reports.Builder` | Report Builder | Drag-and-drop designed reports (in the Reports package; see `orchardcore-report-builder`) | Reports, `OrchardCore.DataPipelines.Core` |

The feature IDs are constants on `ReportsConstants` (`Feature`, `OpenXmlFeature`, `PdfFeature`, `SubscriptionsFeature`, `BuilderFeature`).

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.Reports",
        "CrestApps.OrchardCore.Reports.OpenXml",
        "CrestApps.OrchardCore.Reports.Pdf",
        "CrestApps.OrchardCore.Reports.Subscriptions"
      ]
    }
  ]
}
```

The AI analytics are reports of this framework too: **AI chat session analytics**, **AI chat extracted data** and **AI chat conversion goals** (AI Chat Session Analytics feature, see `orchardcore-ai-chat-analytics`), **AI usage analytics** (AI Usage Analytics feature), and the **AI QA dashboard** (AI Quality).

## Layers and namespaces

- **`CrestApps.OrchardCore.Reports.Abstractions`** holds the contracts and the document model: `IReport`, `IReportRunner`, `ReportDescriptor`, `ReportOptions`, `ReportContext`, `ReportRunMode`, `ReportFilterExtensions`, `IReportExportFormat`, `ReportExportFormatDescriptor`, `ReportsConstants`, `ReportValue`, `AddReport` / `AddReportExportFormat`, and the dashboard widget types `ReportWidgetConstants`, `ReportWidgetPartSettings`, `ReportWidgetPeriod`, `ReportWidgetContent` and `DefineReportWidgetAsync` (namespace `CrestApps.OrchardCore.Reports`); `ReportDocument`, `ReportSection`, `ReportContainer`, `ReportFilter`, `ReportDateRange`, `ReportDefaultDateRange`, `ReportStyle`, `ReportFormat` and the other models (namespace `CrestApps.OrchardCore.Reports.Models`); `IReportManager` and `IReportExportManager` (namespace `CrestApps.OrchardCore.Reports.Services`).
- **`CrestApps.OrchardCore.Reports.Core`** holds the default `ReportManager`, `ReportExportManager` and `CsvReportExportFormat`, plus `ReportTelemetry` and the Report Builder engine (namespace `CrestApps.OrchardCore.Reports.Designer`).
- **`CrestApps.OrchardCore.Reports`** is the Orchard Core module: admin menu, `ReportsController`, views, and `ReportDateRangeFilterDisplayDriver`.

## Contribute a report

What describes a report is static, like the data sources of Orchard Core's Data Pipelines: `Name`, `DisplayName` and `Description` (both `LocalizationSource`), `Category` and `Permission`. `RunAsync` comes from `IReportRunner`. The framework lists, routes to and authorizes reports from their descriptors, and creates a report only to run it.

```csharp
using CrestApps.OrchardCore.Reports;
using CrestApps.OrchardCore.Reports.Models;
using Microsoft.Extensions.Localization;
using OrchardCore.Localization;
using OrchardCore.Security.Permissions;

namespace MyModule.Reports;

public sealed class OrderVolumeReport : IReport
{
    private readonly IOrderReportStore _store;

    internal readonly IStringLocalizer S;

    public OrderVolumeReport(IOrderReportStore store, IStringLocalizer<OrderVolumeReport> stringLocalizer)
    {
        _store = store;
        S = stringLocalizer;
    }

    public static string Name => "my-order-volume";

    public static LocalizationSource DisplayName { get; } = LocalizationSource.Create<OrderVolumeReport>("Order volume");

    public static LocalizationSource Description { get; } = LocalizationSource.Create<OrderVolumeReport>("Orders and revenue per day.");

    public static string Category => ReportsConstants.Categories.Commerce;

    public static Permission Permission => MyPermissions.ViewOrderReports;

    public async Task<ReportDocument> RunAsync(ReportContext context, CancellationToken cancellationToken = default)
    {
        // The period is a filter like any other. Bounds are UTC and null when no date range filter ran.
        var range = context.Filter.GetDateRange();
        var channel = context.Filter.GetOrDefault<string>("Channel");

        var days = await _store.GetDailyTotalsAsync(range.FromUtc, range.ToUtc, channel, cancellationToken);

        var rows = days
            .Select(day => new ReportRow([day.Date.ToString("d"), ReportFormat.Number(day.Orders), day.Revenue.ToString("C")]))
            .ToList();

        rows.Add(new ReportRow(
            [S["Total"].Value, ReportFormat.Number(days.Sum(day => day.Orders)), days.Sum(day => day.Revenue).ToString("C")],
            ReportRowKind.GrandTotal));

        return new ReportDocument()
            .Add(ReportSection.ForMetrics(S["Summary"].Value,
            [
                new ReportMetric(S["Orders"].Value, ReportFormat.Number(days.Sum(day => day.Orders))),
                new ReportMetric(S["Days"].Value, ReportFormat.Number(days.Count)),
            ]))
            .Add(ReportSection.ForChart(S["Orders per day"].Value, new ReportChart
            {
                Type = ReportChartType.Line,
                Labels = days.Select(day => day.Date.ToString("d")).ToList(),
                Datasets = [new ReportChartDataset(S["Orders"].Value, days.Select(day => (double)day.Orders))],
            }, width: 12))
            .Add(ReportSection.ForTable(S["Daily totals"].Value,
            [
                new ReportColumn(S["Day"].Value),
                new ReportColumn(S["Orders"].Value, ReportColumnAlign.End),
                new ReportColumn(S["Revenue"].Value, ReportColumnAlign.End),
            ], rows));
    }
}
```

Register it in a startup that runs only when Reports is enabled. `AddReport<TReport>()` registers the class as scoped and adds its descriptor to `ReportOptions`:

```csharp
using CrestApps.OrchardCore.Reports;
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.Modules;

namespace MyModule;

[RequireFeatures(ReportsConstants.Feature)]
public sealed class ReportsStartup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddReport<OrderVolumeReport>();
    }
}
```

Rules:

- `Name` is the stable route key (`/Admin/Reports/view/{name}`). `IReportManager` throws when two descriptors share a name.
- `Permission` gates the menu entry, the page and the export. Declare it in your own permission provider and grant it to roles through stereotypes.
- `Category` is one of `ReportsConstants.Categories` (`Executive`, `Operations`, `QueueRouting`, `AgentPerformance`, `WorkforcePayroll`, `BillingUsage`, `Commerce`, `CrmCampaigns`, `AIReports`, `ComplianceAudit`, `Technical`, `General`). An empty category is listed under **General**; an unknown category sorts after the known ones.
- Keep calculations independent of the renderer: the same `ReportDocument` is rendered in the browser and serialized by every export format.

Two static members are optional (`static virtual` on `IReport`, `null` by default). `ReportDescriptor.Create<TReport>()` copies them, and a family of reports sets them on each `ReportDescriptor` with `init`:

```csharp
// Needed beside Permission to export: the page hides its export buttons without it, ReportsController.Export
// refuses, and a subscription can neither be saved with a file format nor attach the file.
public static Permission ExportPermission => MyPermissions.ExportOrderReports;

// The period the report opens on (see "The built-in date range").
public static ReportDefaultDateRange DefaultDateRange => ReportDefaultDateRange.LastDays(30);
```

## ReportContext, run mode and user

`ReportContext` carries the `Filter`, the `Mode` and the `User`:

- `Mode` is `ReportRunMode.Display` when the document is rendered on screen, `ReportRunMode.Export` when an export format serializes it. The Reports controller sets `Export` on the export action. A report that pages its rows on screen reads the mode to give an export every matching row. `new ReportContext(filter)` still means `Display`.
- `User` (`ClaimsPrincipal`, settable) is the person the report runs for: the viewer of the page, the export or the dashboard widget, or, for a scheduled subscription, the person who last saved it. A report whose rows depend on who reads it (only the records a person may see, such as tickets of their scope) authorizes against `context.User`, never `IHttpContextAccessor`, which a scheduled run does not have. Set it yourself when you run a report from code.

```csharp
// Inside RunAsync: keep only the queues the person the report runs for may supervise.
// _queueStore is your module's own store; MyPermissions.SuperviseQueue is checked per queue as a resource.
var visible = new List<Queue>();

foreach (var queue in await _queueStore.ListAsync(cancellationToken))
{
    if (context.User is not null &&
        await _authorizationService.AuthorizeAsync(context.User, MyPermissions.SuperviseQueue, queue))
    {
        visible.Add(queue);
    }
}
```

## The report document

`ReportDocument` is an ordered list of `ReportSection`s, added with `Add` (fluent). Each section has a `Title`, an optional `Description` (shown under the title), an optional `EmptyMessage` (shown instead of the content when there is none, such as how to start collecting the data), and a `Width` on the shared twelve-column grid (default 12; `ForChart` defaults to 6). Exports leave `Description` and `EmptyMessage` out.

| Factory | Content |
| --- | --- |
| `ReportSection.ForMetrics(title, metrics)` | `ReportMetric(label, value, hint)` cards |
| `ReportSection.ForTable(title, columns, rows)` | `ReportColumn(label, align, headerStyle)` and `ReportRow(cells, kind)` |
| `ReportSection.ForBars(title, bars)` | Horizontal `ReportBar(label, value, ratio)` with `ratio` from 0 to 1 |
| `ReportSection.ForChart(title, chart, width)` | `ReportChart` with `Type`, `Labels`, `Datasets`, `Stacked`, `ShowLegend`, `PercentageScale` |

- `ReportChartType` is `Line`, `Bar`, `Doughnut`, `Pie`, `Area` or `HorizontalBar`. Charts are drawn by the `CrestApps.OrchardCore.Reports.Charts` script resource (depends on `chart.js`), loaded only when the page has a chart. Exports write a chart as a label and dataset table.
- `ReportRowKind` is `Detail`, `Subtotal` or `GrandTotal`; non-detail rows are emphasized and exported bold.
- `ReportFormat.Number(long)`, `ReportFormat.Percent(rate)` (rate 0 to 1) and `ReportFormat.Duration(seconds)` format values with the invariant culture.
- `ReportValue.UserDisplayName(userName, fallback)` writes a token that the page and the exports replace with the user's rendered `UserDisplayName` shape.
- `ReportValue.Link(text, url)` and `ReportValue.Link(text, url, openInNewTab)` show a link in a table cell on screen (with `target="_blank"` and `rel="noopener noreferrer"` for a new tab) and its text everywhere else (metrics, bars, charts, every export). The URL must be a site path starting with a single `/` or an absolute `http`, `https`, `mailto` or `tel` address (`ReportValue.IsSafeLinkUrl(url)`); anything else yields the text alone. `ReportValue.TryGetLink(value, out text, out url, out openInNewTab)` reads one back in a custom renderer. Build paths with `LinkGenerator.GetPathByAction(httpContext, ...)` so they carry the tenant prefix.
- `new ReportMetric(label, value).WithDescription(text)` (`ReportMetric.Description`) shows a tooltip on an information icon beside the label.
- `ReportColumn.SortKey` and `ReportColumn.Sort` (`ReportColumnSort`: `None`, `Ascending`, `Descending`) back the header sort buttons the Report Builder gives tables that allow sorting: the page draws a sort button on a header whose `SortKey` is set, and export formats ignore both. Coded reports leave them unset.
- `ReportSection.HeaderRows` (`ReportHeaderRow` of `ReportHeaderCell(label, span)`) are header rows drawn above the column headers, as the Report Builder's cross-tabs use. A custom renderer of table sections should draw them.
- `ReportDocument.Containers` (`ReportContainer`: `Id`, `Title`, `Width`, `Height`) frame sections whose `ContainerId` names them. `GetSectionGroups()` returns the sections grouped as the page shows them (Excel writes one worksheet per group, PDF a title band per container, CSV lists sections in order); a custom export format can call it too. `ReportSection.Id`, `Selection` and `GetFilteringSections(section)` back the Report Builder's click-to-filter (see `orchardcore-report-builder`).

### Color-coded cells with ReportStyle

`ReportStyle.Create(color, backgroundColor, bold)` styles a header (`ReportColumn.HeaderStyle`), a row (`ReportRow.WithStyle`) or a single cell (`ReportRow.WithCellStyle(index, style)`, which wins over the row style). Use hexadecimal colors such as `#2563EB`: the HTML renderer also accepts simple named colors, but only hexadecimal colors reach the Excel and PDF exports. The PDF also shades subtotal and grand-total rows as the page does. CSV never carries styles.

```csharp
var columns = new[]
{
    new ReportColumn(S["Queue"].Value, ReportColumnAlign.Start, ReportStyle.Create("#FFFFFF", "#2563EB", bold: true)),
    new ReportColumn(S["Completed"].Value, ReportColumnAlign.End),
};

var rows = new List<ReportRow>
{
    new ReportRow(["Support", "18"]).WithCellStyle(1, ReportStyle.Create("#B91C1C")),
    new ReportRow(["All queues", "18"], ReportRowKind.GrandTotal).WithStyle(ReportStyle.Create(backgroundColor: "#EFF6FF")),
};
```

### Color rules shared with the Report Builder

To color cells by rules instead of by hand, use the public `ReportColumnColorizer` (namespace `CrestApps.OrchardCore.Reports.Designer`, package `CrestApps.OrchardCore.Reports.Core`), the engine the Report Builder colors its columns with. Describe the colors with `ReportColumnColors` (`Color`, `BackgroundColor`, `HeaderColor`, `HeaderBackgroundColor`, a `Scale` of `ReportColorScale`, and `Rules` of `ReportColorRule` with `Operator` as an Orchard Core `DataFilterOperator`, `Values`, `Color` and `Target` `Background` or `Text`), create a colorizer for the column's `DataFieldType`, and ask it for each value's style:

```csharp
using CrestApps.OrchardCore.Reports.Designer;
using OrchardCore.DataSources;

// Inside RunAsync: red text for scores below 60. _localClock is OrchardCore.Modules.ILocalClock.
var colors = new ReportColumnColors
{
    Rules = [new ReportColorRule { Operator = DataFilterOperator.LessThan, Values = ["60"], Color = "#B02A37", Target = ReportColorTarget.Text }],
};

// The values feed the color scale; pass null when the colors have no scale. Relative date rules count from "today".
var colorizer = ReportColumnColorizer.Create(DataFieldType.Decimal, colors, values: null, today: (await _localClock.GetLocalNowAsync()).DateTime);

// HeaderStyleOf returns null here, since these colors don't color the header.
var scoreColumn = new ReportColumn(S["Score"].Value, ReportColumnAlign.End, ReportColumnColorizer.HeaderStyleOf(colors));

foreach (var row in rows)
{
    if (colorizer?.StyleOf(row.Score) is { } style)
    {
        reportRows.Add(new ReportRow([row.Name, row.Score.ToString("N1")]).WithCellStyle(1, style));
    }
    else
    {
        reportRows.Add(new ReportRow([row.Name, row.Score.ToString("N1")]));
    }
}
```

`Create` returns `null` when the colors color nothing; rules win over the scale and the scale over cell colors; a cell given only a background gets a readable text color. `HeaderStyleOf(colors)` returns the header style or `null`. The Surveys reports use it for scores below the pass mark and Net Promoter Score bands.

## Filters

`ReportFilter` is an `Entity` with a `ReportName` and a `Properties` bag. A report declares no fixed filter dimensions: every filter, including the date range, is a `DisplayDriver<ReportFilter>` that writes into the bag. Browser display and export build the filter the same way, so values apply to both.

Typed helpers from `ReportFilterExtensions`:

- `bool TryGet<T>(string key, out T value)` reads a value (enums stored as strings parse).
- `T GetOrDefault<T>(string key)` reads a value or the default.
- `void Set<T>(string key, T value)` writes a value, or removes the key for `null` or an empty string. `Remove(key)` removes it.
- `ReportDateRange GetDateRange()` and `SetDateRange(ReportDateRange range)` read and write `FromUtc`, `ToUtc` and the preset `Key` (stored under `FromUtc`, `ToUtc` and `DateRangeKey`).

### The built-in date range

`ReportDateRangeFilterDisplayDriver` renders for every report at `Content:1`. It uses the shared `DateRangePicker` view component and `date-range-picker` resource from CrestApps Resources (see `orchardcore-crestapps-resources`), with presets (today, yesterday, last 24 hours, last 7, 30 or 90 days, this or last week, month, quarter or year, last 3, 6 or 12 months), **Custom range**, **On or before** and **On or after**.

- A report that declares **no** `DefaultDateRange` opens on today, from `00:00:00` to `23:59:59` in the site's time zone (2.x used the last 30 days). An empty custom range defaults to today `00:00` to `23:59`; **On or before** to today `23:59`; **On or after** to today `00:00`; inverted bounds are swapped.
- A report that declares one opens on it: `ReportDefaultDateRange.AllTime` (no bounds), `LastDays(n)` (`n - 1` days before today through the end of today), `ThisWeek(DayOfWeek.Monday)` or `Today`, resolved in the tenant's local time. It also accepts open-ended ranges (**On or after** and **On or before** reach it with the other bound `null`), the selector offers **All time** (key `all`, `ReportDefaultDateRange.AllTimeKey`), and only a range with both bounds is swapped. Its readers and stores must accept a `null` bound.
- A submitted `23:59` upper bound is treated as `23:59:59`. Local values are converted to UTC with `ILocalClock`.
- Any page can open a report on a period with `From`, `To` (local, `yyyy-MM-ddTHH:mm`) and `Range` in the query string.

### A report-specific filter

Gate the driver to your report with `filter.ReportName`, and write the value with `Set`. The full driver, view model and view are in [references/reports-examples.md](references/reports-examples.md).

```csharp
public sealed class ChannelFilterDisplayDriver : DisplayDriver<ReportFilter>
{
    public override IDisplayResult Edit(ReportFilter filter, BuildEditorContext context)
    {
        if (filter.ReportName != OrderVolumeReport.Name)
        {
            return null;
        }

        return Initialize<ChannelFilterViewModel>("ChannelFilter_Edit", model =>
        {
            model.Channel = filter.GetOrDefault<string>("Channel");
        }).Location("Content:2");
    }

    public override async Task<IDisplayResult> UpdateAsync(ReportFilter filter, UpdateEditorContext context)
    {
        if (filter.ReportName != OrderVolumeReport.Name)
        {
            return null;
        }

        var model = new ChannelFilterViewModel();
        await context.Updater.TryUpdateModelAsync(model, Prefix);
        filter.Set("Channel", model.Channel);

        return Edit(filter, context);
    }
}
```

Register it with `services.AddDisplayDriver<ReportFilter, ChannelFilterDisplayDriver>()` in the same `[RequireFeatures(ReportsConstants.Feature)]` startup. A driver shared by many reports can instead check whether the report implements `IReportFilterMetadata` and lists the driver's filter name in `FilterNames` (`_reportManager.GetReport(filter.ReportName) is IReportFilterMetadata metadata`), as the Omnichannel and Contact Center filters do.

## A family of reports

When one class runs many reports that differ only by what they measure, it cannot describe each with static members. Implement `IReportRunner` and add a `ReportDescriptor` per report to `ReportOptions`, with a factory that creates the runner:

```csharp
private static readonly ObjectFactory<CatalogReport> _factory =
    ActivatorUtilities.CreateFactory<CatalogReport>([typeof(CatalogReportKind)]);

services.Configure<ReportOptions>(options => options.Add(new ReportDescriptor(
    "my-volume-report",
    LocalizationSource.Create<ReportsStartup>("Volume"),
    LocalizationSource.Create<ReportsStartup>("How much work came in, by day."),
    ReportsConstants.Categories.Operations,
    MyPermissions.ViewReports,
    typeof(CatalogReport),
    services => _factory(services, [CatalogReportKind.Volume]))));
```

Another feature can add or remove reports of the family through the same options. Omnichannel (enterprise activity reports) and Contact Center (interaction and agent workforce catalogs) use this pattern.

## Using reports from code

- `IReportManager.GetReports()` lists `ReportDescriptor`s without creating reports; `GetDescriptor(name)` finds one; `GetReport(name)` creates the `IReportRunner` to run.
- `IReportExportManager.GetFormats()` lists `ReportExportFormatDescriptor`s; `GetDescriptor(name)` and `GetFormat(name)` resolve one by name, ignoring case.
- Localize a descriptor's `DisplayName` and `Description` with `IStringLocalizerFactory.Localize(source)`. `ReportDescriptor.DisplayName`, `ReportDescriptor.Description` and `ReportExportFormatDescriptor.DisplayName` are `[JsonIgnore]`: a `LocalizationSource` is never serialized, so persist the report `Name` and localize when shown.
- Always authorize `descriptor.Permission` before running a report for a user, and also `descriptor.ExportPermission` (when not `null`) before exporting it.
- To get the run measured like the admin pages do (`report.coded.run` span, `crestapps.report.coded.duration`), call `ReportTelemetry.RunCodedReportAsync(runner, descriptor, context, cancellationToken)` (namespace `CrestApps.OrchardCore.Reports.Designer`, package `CrestApps.OrchardCore.Reports.Core`) instead of `RunAsync`.

```csharp
var descriptor = _reportManager.GetDescriptor("my-order-volume");

if (descriptor is null || !await _authorizationService.AuthorizeAsync(User, descriptor.Permission))
{
    return Forbid();
}

var filter = new ReportFilter { ReportName = descriptor.Name };
filter.SetDateRange(new ReportDateRange { FromUtc = fromUtc, ToUtc = toUtc, Key = "custom" });

var document = await _reportManager.GetReport(descriptor.Name)
    .RunAsync(new ReportContext(filter, ReportRunMode.Export) { User = User }, cancellationToken);

var csv = _exportManager.GetFormat(ReportsConstants.CsvExportFormat).Serialize(document);
```

The admin pages replace `ReportValue.UserDisplayName` tokens through `ReportDisplayValueResolver` (`ResolveAsync(document)`, in the Reports module); call it yourself before serializing when your report writes such tokens.

## Export formats

An export format is static too: `Name`, `DisplayName` (a `LocalizationSource`), `Extension` (with its dot) and `ContentType`, plus `byte[] Serialize(ReportDocument document)`. Register it with `services.AddReportExportFormat<TFormat>()`. CSV (`csv`, `ReportsConstants.CsvExportFormat`) ships with Reports; Reports (OpenXml) adds `xlsx` (`ReportsConstants.XlsxExportFormat`), one worksheet per section group with styles applied; Reports (PDF) adds `pdf` (`ReportsConstants.PdfExportFormat`, `PdfReportExportFormat`). One format renders as an **Export** button; several render as an **Export** dropdown. A full example is in [references/reports-examples.md](references/reports-examples.md).

### PDF exports

- The PDF is laid out like the page: title, metric cards, tables with headers repeated on every page and their cell colors, progress bars, line, bar, area and pie charts (with Report Builder reference lines), container title bands, and numbered pages. Pages are US Letter and turn landscape when a table is too wide. Each column gets room for its longest word; a word too long for its column, such as a URL, is broken.
- It draws with the shared PDF building block (`CrestApps.OrchardCore.Pdf.Core`, namespace `CrestApps.OrchardCore.Pdf`: `PdfFontSet`, `PdfFontFace`, `PdfText`, `PdfCanvas`, and `PdfColor` from `CrestApps.OrchardCore.Pdf.Abstractions`) over the Apache-2.0 PdfPig library; no AGPL or commercial PDF library (such as PDFsharp-MigraDoc) is allowed into the build.
- It embeds an installed TrueType font (`PdfFontSet.GetInstalled("Arial")`: Arial or a stand-in, preferring Liberation Sans from `fonts-liberation`; bold uses the bold face or an outlined regular face). On a host with no usable font, such as a slim container image, it falls back to Helvetica and writes ASCII only (accents dropped, other characters as `?`), logs event 14400 once and counts `crestapps.report.pdf.font_fallbacks`. Install a font package for other text. Glyphs the font lacks (emoji, CJK with Liberation Sans) become `?`. There is no right-to-left shaping; export Arabic or Hebrew reports to Excel.
- Subscriptions, Report Builder workflow tasks and share-link exports can all use `pdf` once the feature is on.

## Admin area

Enabling Reports adds the top-level **Reports** admin menu (`ReportsAdminMenu`, shown when at least one report is registered): **Reports → {category} → {report}**, each item gated by the report's permission. Report Subscriptions add **Reports → Subscriptions**, and the Report Builder adds **Reports → Report builder**, **Report views** and **Report groups** (see `orchardcore-report-builder`).

- `/Admin/Reports` lists the reports the user may run; the menu groups them by category in a fixed order (Executive, Operations, Queue and routing, Agent performance, Workforce and payroll, Billing and usage, Commerce, CRM and campaigns, Artificial intelligence reports, Compliance and audit, Technical and IT, General) and alphabetizes inside each.
- `/Admin/Reports/view/{name}` shows the filter form, the document and the export actions.
- `/Admin/Reports/view/{name}/export/{format}` exports with the same filter (CSV when no format is given).
- Other modules adding items under **Reports** use a menu priority below `ReportsConstants.AdminMenuPriority` so the top item keeps its `reports` id and icon.

## Report subscriptions

`CrestApps.OrchardCore.Reports.Subscriptions` emails a registered report on a schedule. A `ReportSubscription` (a catalog item with `ReportSubscriptionIndex`, declared `.ExclusiveToDocumentType().SingleRecordPerDocument()`) holds `Name`, `ReportName`, `Frequency` (`Daily`, `Weekly` on `DayOfWeek`, `Monthly` on `DayOfMonth` 1 to 28), `Hour` in the site's time zone, `Recipients` (comma separated), an optional `AttachmentFormat` (`csv`, `xlsx`, `pdf`), `IsEnabled`, and `NextRunUtc`, `LastRunUtc`, `LastError`.

- A run covers the day, the seven days or the calendar month before it, midnight to midnight in the site's time zone (`ReportSubscriptionSchedule`).
- The **Report subscriptions** background task (`ReportSubscriptionsBackgroundTask`, `*/5 * * * *`, distributed lock) sends due subscriptions; a late run still covers the period it was due for. One subscription that fails, including an email provider timeout, is logged and counted as failed without stopping the others; it is tried again when next due.
- The report runs **as the person who last saved the subscription** (`ModifiedBy`, else `CreatedBy`, resolved by `ReportOwnerPrincipalResolver` and passed as `ReportContext.User`). It is sent only while that person still holds the report's `Permission`; otherwise nothing is sent and `LastError` says they may no longer view it.
- The email body is the report as it looks on screen (`ReportRunMode.Display`); the attachment comes from a second run in `ReportRunMode.Export`, named `{report}-{yyyyMMdd}-to-{yyyyMMdd}{extension}`.
- For a report with an `ExportPermission`, the file is attached only while the saver holds it: saving refuses a file format without it, and a scheduled run that finds it gone sends nothing and records why in `LastError`.
- Other recorded errors: no email service, no recipients, report unavailable (its feature is off), email send failure. Each run is measured (`crestapps.report.subscription.sends` with `reason`).
- Subscriptions cover the coded reports only; a Report Builder report is emailed with the **Email Report** workflow task (see `orchardcore-report-builder`).
- **Reports → Subscriptions** (`/Admin/Reports/subscriptions`) is an Orchard Core `AdminList` (see `orchardcore-admin-lists`) that needs `ManageReportSubscriptions` (**Manage report subscriptions**, Administrator by default). It lists only reports the person may run. The editor is built with `IDisplayManager<ReportSubscriptionEditViewModel>` (`ReportSubscriptionEditDisplayDriver`) and groups its fields in the **General**, **Schedule** and **Delivery** cards; **Save and send now** sends at once without moving the schedule.
- The Email feature must be configured, or each run records the error.

## Dashboard widgets

With Orchard Core's **Admin Dashboard** (`OrchardCore.AdminDashboard`, `ReportWidgetConstants.AdminDashboardFeature`) enabled next to Reports, any report can be shown on the admin dashboard; there is no extra feature. **Manage dashboard** > **Add widget** offers the generic **Report** widget (`ReportWidget` type) and every ready-made widget, all built on `ReportWidgetPart` (`ReportName`, `Period`, `From`, `To`, `Show`, `MaxRows`, `CacheMinutes`):

| Option | Values |
| --- | --- |
| **Period** (`ReportWidgetPeriod`) | `Today`, `Yesterday`, `Last7Days`, `Last30Days`, `Last90Days`, `ThisMonth`, `LastMonth`, `ThisYear`, `Last12Months`, `AllTime`, `Custom`; all but `Custom` move with the clock in the site's time zone and become the report's date range filter |
| **Show** (`ReportWidgetContent`) | `FiguresAndTables` (default), `FiguresOnly`, `TablesOnly`, `ChartsOnly`, `Everything` |
| **Rows per table** | Rows of each table and bars of each bar list; a total row stays |
| **Keep for (minutes)** | Result cached in the tenant memory cache per widget, its last change, period, show, rows, language and **viewer** (`NameIdentifier`), since a report may show each person only what they may see; `ReportWidgetConstants.DefaultCacheMinutes` (30) by default; `0` runs on every visit; saving the widget starts over |

A viewer sees a widget's numbers only when they hold the report's permission (checked on every visit, before the cache). The widget runs the report with `ReportContext.User` set to the viewer. A failing report shows a message in its own tile and is not cached.

Ship a ready-made widget from a migration with `DefineReportWidgetAsync`, which creates a non-draftable `DashboardWidget` type with `TitlePart` and `ReportWidgetPart` fixed to one report. Register the migration in a startup that requires both features:

```csharp
using CrestApps.OrchardCore.Reports;
using OrchardCore.ContentManagement.Metadata;
using OrchardCore.Data.Migration;

namespace MyModule.Migrations;

public sealed class OrderReportWidgetMigrations : DataMigration
{
    private readonly IContentDefinitionManager _contentDefinitionManager;

    public OrderReportWidgetMigrations(IContentDefinitionManager contentDefinitionManager)
    {
        _contentDefinitionManager = contentDefinitionManager;
    }

    public async Task<int> CreateAsync()
    {
        await _contentDefinitionManager.DefineReportWidgetAsync(
            "OrderVolumeWidget",
            "Order Volume",
            "Orders and revenue per day.",
            new ReportWidgetPartSettings
            {
                ReportName = "my-order-volume",
                DefaultPeriod = ReportWidgetPeriod.Last30Days,
                DefaultContent = ReportWidgetContent.FiguresOnly,
                DefaultMaxRows = 5,
            });

        return 1;
    }
}
```

```csharp
[RequireFeatures(ReportsConstants.Feature, ReportWidgetConstants.AdminDashboardFeature)]
public sealed class ReportWidgetsStartup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddDataMigration<OrderReportWidgetMigrations>();
    }
}
```

Orders, Inventory, Reviews, Shipping, Downloads and Subscriptions ship ready-made widgets this way (for example Sales Overview on `order-sales`, Low Stock on `stock-on-hand`, Subscription Revenue on `subscription-revenue`). The **Sales Summary** and **Subscription Summary** widgets are not report widgets; they count records directly. With the Report Builder enabled too, the **Custom Report** widget (`ReportDesignWidget`, `ReportDesignWidgetPart`) shows a published designed report or a view; see `orchardcore-report-builder`.

## Upgrading from 2.x

- Replace `services.AddScoped<IReport, TReport>()` with `services.AddReport<TReport>()`.
- Make `Name`, `DisplayName`, `Description`, `Category` and `Permission` `static`. `DisplayName` and `Description` become `LocalizationSource` (`LocalizationSource.Create<TReport>("...")`) instead of `LocalizedString`.
- `ReportFilter.FromUtc`, `ToUtc`, `DateRangeKey` and `ReportContext.FromUtc`, `ToUtc` are gone. Use `context.Filter.GetDateRange()` and `filter.SetDateRange(...)`; read other values with `TryGet`, `GetOrDefault` and `Set`.
- `IReportManager.GetReports()` and `GetDescriptor(name)` return `ReportDescriptor`s; `GetReport(name)` returns an `IReportRunner`; `FindByName` is removed.
- `IReportProvider` is replaced by `ReportOptions` plus `IReportRunner` and one `ReportDescriptor` per report.
- `IReportExportFormat` members `Name`, `DisplayName`, `Extension`, `ContentType` are static; register with `AddReportExportFormat<TFormat>()`; `IReportExportManager.GetFormats()` returns `ReportExportFormatDescriptor`s.
- Report pages now open on today instead of the last 30 days.
- The Supervisor role now defaults to `ViewOmnichannelReports` and `RunPhoneNumberVerificationsReport`; on existing tenants grant them under **Access control → Roles**.
- Report metrics dropped the `crestapps.report.id`, `crestapps.report.query.id` and `crestapps.report.data_set` tags (still on spans) and the `crestapps.report.outcome` tag; use `outcome` (`ok`, `error`, `cancelled`) and, on `crestapps.report.run.failures`, `crestapps.report.level` (`run`, `query`).

## AI Tools

With Orchard Core AI Agent (`CrestApps.OrchardCore.AI.Agent`) on, these tools can be ticked on an AI profile, an agent or a chat interaction, and the ones that ask for no approval on the MCP server. Each needs the permission of the matching admin action, checked for the person chatting on every call; `*` marks the ones that ask for approval.

- Report (`CrestApps.OrchardCore.Reports`): `listReports`, `getReport`, `runReport`, `exportReport`
- Report subscription (`CrestApps.OrchardCore.Reports.Subscriptions`): `listReportSubscriptions`, `saveReportSubscription`*, `sendReportSubscription`*, `deleteReportSubscription`*

The ready-made `reports-agent` agent uses them, and a role needs **Access AI agent - *agent name*** to reach it in a chat.

See `orchardcore-ai-tools` and `orchardcore-ai-agent`.

## Troubleshooting

- **Report missing from the menu**: the startup that calls `AddReport` lacks `[RequireFeatures(ReportsConstants.Feature)]` or its feature is off, or the user lacks the report's permission.
- **"More than one report is registered with the name"**: two descriptors share a `Name`; names must be unique across modules.
- **Custom filter shows on every report**: the driver does not check `filter.ReportName` (or `IReportFilterMetadata`).
- **Export differs from the screen**: the report pages rows on screen; give the full result when `context.Mode == ReportRunMode.Export`.
- **Colors missing in Excel**: use hexadecimal colors; named colors are HTML only.
- **Date range empty in `RunAsync`**: `GetDateRange()` returns null bounds when no date range filter wrote them, such as when a report is run from code, or when a report with a `DefaultDateRange` runs on **All time** or an open-ended range; set it with `SetDateRange` and handle `null` bounds.
- **Export buttons missing for some users**: the report declares an `ExportPermission` they lack.
- **PDF shows `?` instead of letters**: the host has no TrueType font with those glyphs (Helvetica fallback writes ASCII only); install a font package such as `fonts-liberation`, or export to Excel.
- **Subscription not sent, `LastError` says the saver may no longer view it**: the person who last saved it lost the report's permission or account; open and save it as someone who holds it.
- **A report shows everything, or nothing, in a subscription or widget**: it reads the current user from the request; read `context.User` instead.
- **Report widget missing from 'Add widget'**: Admin Dashboard or Reports is off, or the widget startup lacks `[RequireFeatures(ReportsConstants.Feature, ReportWidgetConstants.AdminDashboardFeature)]`.

## Telemetry

Coded report runs, exports, subscriptions and widgets emit spans and metrics on the `CrestApps.OrchardCore.Reports` source and meter (`ReportTelemetry`, package `CrestApps.OrchardCore.Reports.Core`): `report.coded.run` and `crestapps.report.coded.duration` (tags `crestapps.report.name`, `crestapps.report.mode`, `outcome`), `report.export` and `crestapps.report.exports`, `.export.duration`, `.export.size`, `.export.rows` (tag `format`), `report.subscription.send` and `crestapps.report.subscription.sends` (`trigger`, `outcome`, `reason`), and `crestapps.report.widget.requests` (`crestapps.report.kind`, `crestapps.report.cache`). A coded report that reads a whole index can call `ReportTelemetry.RecordCodedIndexRows(Name, rows, logger)`, which warns (event 14001) from 50,000 rows. Collect it with the `CrestApps.OrchardCore.*` wildcard (see `orchardcore-opentelemetry`); the full list of spans, metrics and log ids is in the `orchardcore-report-builder` skill's large-data and telemetry reference.
