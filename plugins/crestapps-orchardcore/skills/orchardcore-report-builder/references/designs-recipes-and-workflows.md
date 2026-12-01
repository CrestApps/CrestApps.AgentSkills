# Designs, recipes, deployment and workflows

## The design model

A designed report is a `ReportDesign` and a reusable view a `ReportView`; both are catalog items (`itemId`). Designs are serialized with web JSON defaults (camelCase, case-insensitive) and enum values by name.

| `ReportDesign` property | Meaning |
| --- | --- |
| `displayText`, `description` | Title (required), description |
| `groupId` | The `ReportGroup` the report is listed under (`category` is obsolete, read only to migrate) |
| `query` | The main `ReportQueryDefinition` |
| `queries` | Other queries: `ReportNamedQuery` with `id`, `name`, `query` |
| `containers` | `ReportContainerDefinition` with `id`, `title`, `width` (1 to 12), `height` (pixels, `0` grows, at most 2000) |
| `visuals` | `ReportVisualDefinition` list |
| `showInAdminMenu` | Pin the report to the admin **Reports** menu |
| `sharedUserNames`, `sharedRoles` | Who may run it (`Anonymous` needs `ShareReportsPublicly`, `Authenticated` means every signed-in user) |
| `allowExport` | Viewers may export (default `true`) |
| `runOnRequest` | Open with the filters only until the viewer clicks **Run report**; exports, workflow tasks, share link exports and widgets always run it |
| `ownerId`, `author`, `createdUtc`, `modifiedUtc` | Owner and audit data |

`ReportView` has `displayText`, `description`, `query`, `ownerId`, `author`, `createdUtc`, `modifiedUtc` and `refreshIntervalMinutes` (`0` live, otherwise at least 15).

`ReportQueryDefinition` (namespace `CrestApps.OrchardCore.Reports.Designer`):

| Property | Items |
| --- | --- |
| `dataSets` | `ReportDataSetReference`: `alias`, `source` (data source name), `dataSet`, `displayName` |
| `joins` | `ReportJoinDefinition`: `alias` (the joined data set), `type` (`DataJoinType`: `Inner`, `Left`, `Right`, `Full`), `conditions` of `{ leftField, rightField }` |
| `calculatedFields` | `ReportCalculatedField`: `name`, `label`, `expression` (see `formulas.md`) |
| `filters` | `ReportFilterDefinition`: `id`, `field`, `stage` (`Rows` or `Result`), `operator` (`DataFilterOperator`, such as `Equals`, `NotEquals`, `In`, `NotIn`, `GreaterThan`, `GreaterThanOrEqual`, `LessThan`, `LessThanOrEqual`, `Between`, `InLastDays`, `InNextDays`, `IsEmpty`, `IsNotEmpty`), `values` (strings), `exposed`, `label`, `control` (`Auto`, `Text`, `Select`, `MultiSelect`, `DateRange`, `NumberRange`, `Boolean`, `RelativeDate`), `optionSource` (`kind` `Data`, `DataSet` or `List`; `source`, `dataSet`, `valueField`, `textField`; `items` of `{ value, text }`), `allowExclude` |
| `columns` | `ReportColumnDefinition`: `id`, `field`, `label`, `aggregate` (`DataAggregate`: `None`, `Count`, `CountDistinct`, `Sum`, `Average`, `Min`, `Max`, `Median`), `transform` (`DataFieldTransform`: `None`, `Hour`, `Day`, `Week`, `DayOfWeek`, `Month`, `MonthOfYear`, `Quarter`, `Year`), `format` (.NET format string), `hidden`, `shelf` (`Columns` or `Rows`), `colors` (`ReportColumnColors`), `showAs` (`Value`, `PercentOfTotal`, `RunningTotal`, `DifferenceFromPrevious`, `PercentDifference`, `Rank`), `showAsDirection` (`Down`, `Across`, `Table`), `link` (`url`, `text`, `openInNewTab`) |
| `sorts` | `ReportSortDefinition`: `columnId`, `descending` |
| `limit` | Optional row limit |

Fields are referenced as `alias.FieldName` (such as `Article.Owner`); calculated fields by `name`. A result-stage filter's `field` is a column `id`. When any column has an aggregate, rows are grouped by the other columns.

`ReportVisualDefinition`: `id`, `type` (`Table`, `Chart`, `Metrics`, `Pivot`), `title`, `width` (1 to 12), `containerId`, `queryId` (`null` for the main query), `action` (`columnId` and `targets` of `{ visualId, field }`), `chartType` (`Line`, `Bar`, `Doughnut`, `Pie`, `Area`, `HorizontalBar`), `categoryColumnId`, `seriesColumnId`, `valueColumnIds`, `columnIds`, `showTotals`, `showSubtotals`, `allowSorting`, `stacked`, `showLegend`, `referenceLines` (`columnId`, `kind` of `Average`, `Median` or `Constant`, `value`, `label`).

`colors` on a column: `headerColor`, `headerBackgroundColor`, `color`, `backgroundColor`, `scale` (`lowColor`, `midColor`, `highColor`, `target`) and `rules` (each `operator` as a `DataFilterOperator`, `values`, `color`, `target`); `target` is `Background` or `Text`. Use hexadecimal colors.

A `RelativeDate` filter's `values` hold a number of days (`"30"`) or a period token (`this:month`, `previous:quarter`, `todate:year`, `last:3:month`, `next:2:week`; units `day`, `week`, `month`, `quarter`, `year`), with the operator `InLastDays`. A column `link` fills `{value}` (the cell) and `{columnId}` (another column of the row) and renders only site paths and `http`, `https`, `mailto` and `tel` addresses.

A column shown as `PercentOfTotal` or `PercentDifference` defaults to the `P1` format unless its own format is a percent format; `Rank` uses `N0`.

Column **Format** defaults: whole numbers `N0`, decimals `#,##0.##`, dates `d`, date-times `g` (`d` at midnight). Booleans show as Yes and No, **Month** as month and year, **Day of week** and **Month of year** as names. A table with `showSubtotals` adds a subtotal after each group of its leading dimensions, innermost first.

## ReportDesigns recipe step

The step imports `Groups` first, then `Views`, then `Reports`. Items are matched by `itemId` (letters, digits, `-` and `_`, at most 64 characters) and replaced, or created with that id. `OwnerUserName` sets the owner when a user with that name exists; otherwise `ownerId` is kept. An item without a valid `itemId` or a `displayText` is a recipe error.

An item that names no owner the site knows gets the first owner the step allows:

| Step property | Owner |
| --- | --- |
| `DefaultOwnerUserName` | That user, when the site has one; otherwise warning 14113 and the next owner |
| `OwnedBySuperUser` (`true`) | The super user. During setup, the one setup is creating (Orchard Core runs the setup recipe first and puts the user's id and user name in the recipe environment); after setup, the enabled super user the site settings name (otherwise warning 14114) |
| (none) | The person who runs the recipe, when someone is signed in |

An item that gets none of these (a setup recipe without `OwnedBySuperUser`) has no owner and cannot run. An item given a default owner and no `author` takes the owner's user name. Items that name their own owner keep it. Code that seeds reports outside a request, such as a feature-enabled handler, sets one of the step properties instead of `ownerId` and `author` on each item.

A group (`itemId`, `displayText`, `parentId`, `order`) may name a parent that comes later in the step; a group whose parent is missing or that would nest under itself is imported at the top level. A report names its group by `groupId` (a group in the step or on the site), by `group` (a path such as `"Sales / Regional"`, each name found ignoring case under the previous one and created when missing, which ready-made reports use), or by the legacy `category` (a top-level group, found or created). A report with an unknown `groupId` and neither `group` nor `category` is in no group. Designs are not checked against the site's data sources on import; a missing source is reported when the report runs. Importing a changed or live view drops its stored rows.

```json
{
  "steps": [
    {
      "name": "ReportDesigns",
      "Groups": [
        { "itemId": "content", "displayText": "Content", "order": 1 },
        { "itemId": "content-authors", "displayText": "Authors", "parentId": "content" }
      ],
      "Views": [
        {
          "itemId": "articles-with-authors",
          "displayText": "Articles with authors",
          "refreshIntervalMinutes": 60,
          "query": {
            "dataSets": [
              { "alias": "Article", "source": "Contents", "dataSet": "Article", "displayName": "Article" },
              { "alias": "Users", "source": "Users", "dataSet": "Users", "displayName": "Users" }
            ],
            "joins": [
              {
                "alias": "Users",
                "type": "Left",
                "conditions": [ { "leftField": "Article.Owner", "rightField": "Users.UserId" } ]
              }
            ],
            "columns": [
              { "id": "title", "field": "Article.DisplayText", "label": "Title" },
              { "id": "author", "field": "Users.UserName", "label": "Author" },
              { "id": "created", "field": "Article.CreatedUtc", "label": "Created" }
            ]
          },
          "OwnerUserName": "admin"
        }
      ],
      "Reports": [
        {
          "itemId": "articles-per-author",
          "displayText": "Articles per author",
          "groupId": "content-authors",
          "showInAdminMenu": true,
          "allowExport": true,
          "sharedRoles": [ "Editor" ],
          "query": {
            "dataSets": [
              { "alias": "Article", "source": "Contents", "dataSet": "Article", "displayName": "Article" },
              { "alias": "Users", "source": "Users", "dataSet": "Users", "displayName": "Users" }
            ],
            "joins": [
              {
                "alias": "Users",
                "type": "Left",
                "conditions": [ { "leftField": "Article.Owner", "rightField": "Users.UserId" } ]
              }
            ],
            "filters": [
              {
                "id": "period",
                "field": "Article.CreatedUtc",
                "stage": "Rows",
                "operator": "InLastDays",
                "values": [ "30" ],
                "exposed": true,
                "label": "Created",
                "control": "RelativeDate"
              }
            ],
            "columns": [
              { "id": "author", "field": "Users.UserName", "label": "Author" },
              { "id": "articles", "field": "Article.ContentItemId", "label": "Articles", "aggregate": "CountDistinct" }
            ],
            "sorts": [ { "columnId": "articles", "descending": true } ]
          },
          "visuals": [
            { "id": "chart", "type": "Chart", "title": "Articles per author", "chartType": "Bar", "categoryColumnId": "author", "valueColumnIds": [ "articles" ], "width": 6 },
            { "id": "table", "type": "Table", "title": "Detail", "columnIds": [ "author", "articles" ], "showTotals": true, "width": 6 }
          ],
          "OwnerUserName": "admin"
        }
      ]
    }
  ]
}
```

The easiest way to get an exact shape is to build the report in the builder on a site where it works and export it with a deployment plan.

### A setup recipe with links, sorting and a report that waits to be run

A setup recipe ships a starter report owned by the super user setup creates. Each title opens the article's editor through a hidden id column, viewers sort the table by its headers, pick authors by name while the filter compares user ids, and can exclude the authors they pick:

```json
{
  "steps": [
    {
      "name": "ReportDesigns",
      "OwnedBySuperUser": true,
      "Reports": [
        {
          "itemId": "recent-articles",
          "displayText": "Recent articles",
          "group": "Starter reports",
          "runOnRequest": true,
          "query": {
            "dataSets": [ { "alias": "Article", "source": "Contents", "dataSet": "Article" } ],
            "filters": [
              {
                "id": "period",
                "field": "Article.CreatedUtc",
                "stage": "Rows",
                "operator": "InLastDays",
                "values": [ "todate:month" ],
                "exposed": true,
                "label": "Created",
                "control": "RelativeDate"
              },
              {
                "id": "author",
                "field": "Article.Owner",
                "stage": "Rows",
                "operator": "In",
                "values": [],
                "exposed": true,
                "label": "Author",
                "control": "MultiSelect",
                "allowExclude": true,
                "optionSource": { "kind": "DataSet", "source": "Users", "dataSet": "Users", "valueField": "UserId", "textField": "UserName" }
              }
            ],
            "columns": [
              { "id": "id", "field": "Article.ContentItemId", "hidden": true },
              {
                "id": "title",
                "field": "Article.DisplayText",
                "label": "Title",
                "link": { "url": "/Admin/Contents/ContentItems/{id}/Edit", "openInNewTab": true }
              },
              { "id": "created", "field": "Article.CreatedUtc", "label": "Created" }
            ],
            "sorts": [ { "columnId": "created", "descending": true } ]
          },
          "visuals": [ { "id": "table", "type": "Table", "columnIds": [ "title", "created" ], "allowSorting": true } ]
        }
      ]
    }
  ]
}
```

A filter whose choices are typed uses `"optionSource": { "kind": "List", "items": [ { "value": "NV", "text": "Nevada" }, { "value": "CA" } ] }`. A site path in a link is written as it is, with no tenant URL prefix added, so on a tenant with a prefix write it into the template (`/sales/Admin/...`).

### A dashboard with two queries, containers and a click action

Clicking an agent in the table filters the trend chart, which reads another query of the same data set:

```json
{
  "steps": [
    {
      "name": "ReportDesigns",
      "Reports": [
        {
          "itemId": "call-quality",
          "displayText": "Call quality",
          "group": "Contact Center / Quality",
          "query": {
            "dataSets": [ { "alias": "c", "source": "MyCalls", "dataSet": "Call" } ],
            "columns": [
              { "id": "agent", "field": "c.Agent" },
              { "id": "score", "field": "c.Score", "aggregate": "Average", "colors": { "rules": [ { "operator": "LessThan", "values": [ "50" ], "color": "#DC2626", "target": "Background" } ] } },
              { "id": "share", "field": "c.CallId", "aggregate": "Count", "showAs": "PercentOfTotal" }
            ]
          },
          "queries": [
            {
              "id": "byDay",
              "name": "By day",
              "query": {
                "dataSets": [ { "alias": "c", "source": "MyCalls", "dataSet": "Call" } ],
                "columns": [
                  { "id": "day", "field": "c.StartedUtc", "transform": "Day" },
                  { "id": "score", "field": "c.Score", "aggregate": "Average" }
                ]
              }
            }
          ],
          "containers": [
            { "id": "agents", "title": "Agent scorecard", "width": 6, "height": 400 },
            { "id": "trend", "title": "Score trend", "width": 6, "height": 400 }
          ],
          "visuals": [
            {
              "id": "agentTable",
              "type": "Table",
              "containerId": "agents",
              "action": { "columnId": "agent", "targets": [ { "visualId": "trendChart" } ] }
            },
            {
              "id": "trendChart",
              "type": "Chart",
              "queryId": "byDay",
              "containerId": "trend",
              "chartType": "Line",
              "categoryColumnId": "day",
              "valueColumnIds": [ "score" ],
              "referenceLines": [ { "columnId": "score", "kind": "Average" }, { "kind": "Constant", "value": 80, "label": "Target" } ]
            }
          ],
          "OwnerUserName": "admin"
        }
      ]
    }
  ]
}
```

## Deployment step

**Designed Reports and Views** (`ReportDesignsDeploymentStep`, category **Reporting**) writes a `ReportDesigns` step. `IncludeAll` (default `true`) exports every report, view and report group, including ones created later; otherwise `ReportIds` and `ViewIds` pick them, and the views any of their queries read and the groups they sit in (with their parents, parents first) are added. Import an exported file under **Tools > Deployments > JSON Import** or **Package Import**; importing it again replaces the same reports. Each item carries `OwnerUserName`; share links are never exported. In a `DeploymentPlans` recipe:

```json
{
  "steps": [
    {
      "name": "DeploymentPlans",
      "Plans": [
        {
          "Name": "Reports",
          "Steps": [
            {
              "Type": "ReportDesignsDeploymentStep",
              "Step": { "IncludeAll": false, "ReportIds": [ "articles-per-author" ], "ViewIds": [] }
            }
          ]
        }
      ]
    }
  ]
}
```

## Workflow activities

Registered by `ReportsWorkflowsStartup` (Report Builder + `OrchardCore.Workflows`) and `ReportsEmailWorkflowsStartup` (+ `OrchardCore.Email`), all in the **Reports** category.

Events (`ReportRunEvent`, `ReportExportedEvent`, `ReportPublishedEvent`) take `ReportIds` (empty for every report), are correlated by the report id, and have the outcome `Done`. Run and export are raised from the admin page (`Source` `Admin`), the shared page (`Shared`) or a share link (`Link`); publish from `ReportDesignHistoryService.PublishAsync`. Workflow input: `ReportId`, `ReportTitle`, `UserName` (null for anonymous), `Source`, `FilterValues`, and `RowCount`, `Format` or `VersionNumber`. Reports run by the tasks raise no events, so a workflow can run its own trigger report without looping.

Tasks find the report by `ReportId` or `ReportIdExpression` (Liquid) and take filter values from `Filters` (one `filterId = value` per line, Liquid; repeat a line for several values). They run with the report **owner's** access. A missing or unpublished report takes `Failed`. `OutputName` renames the output.

| Task | Outcomes | Output |
| --- | --- | --- |
| `RunReportTask` | `Done`, `No rows`, `Failed` | `Report`: `ReportId`, `Title`, `RowCount`, `Columns`, `Rows` (at most 1,000 dictionaries by column label), `Errors` |
| `ExportReportTask` (`Format`: `csv`, `xlsx` or `pdf` as their features allow; `MediaFolder`) | `Done`, `Failed` | `ReportFile`: `ReportId`, `Title`, `FileName`, `ContentType`, `Format`, `RowCount`, `Size`, and `Path` and `Url` (with a media folder, needs Media) or `Base64` |
| `EmailReportTask` (`To` required, `Cc`, `Bcc`, `Subject`, `Body`, `AttachmentFormat` default `csv`, also `xlsx` or `pdf`, `IncludeReport` default `true`) | `Done`, `Failed` | None; metrics and tables rendered as inline-styled HTML, with cross-tab header rows and column colors |
| `CreateReportShareLinkTask` (`Recipients`, `Note`, `ExpiresAfterDays` default 7, `MaxUses`, `AllowExport`, `NotifyByEmail` default `true`) | `Done`, `Failed` | `ReportShareLink`: `ReportId`, `Title`, `Url`, `LinkId`, `ExpiresUtc`, `Recipients`, `Notified` |

`Workflow.LastResult` is the output of run and export, the link URL for the share link task, and the report id for the email task. Share link URLs use the site's base URL (set it for timer-started workflows).

A workflow that emails a report each time a new version is published (import the report first with the same id):

```json
{
  "steps": [
    {
      "name": "WorkflowType",
      "data": [
        {
          "WorkflowTypeId": "report-published-email",
          "Name": "Email report on publish",
          "IsEnabled": true,
          "IsSingleton": false,
          "DeleteFinishedWorkflows": true,
          "Activities": [
            {
              "ActivityId": "published",
              "Name": "ReportPublishedEvent",
              "X": 0,
              "Y": 0,
              "IsStart": true,
              "Properties": { "ReportIds": [ "articles-per-author" ] }
            },
            {
              "ActivityId": "email",
              "Name": "EmailReportTask",
              "X": 300,
              "Y": 0,
              "IsStart": false,
              "Properties": {
                "ReportId": "articles-per-author",
                "To": "manager@example.com",
                "AttachmentFormat": "csv",
                "IncludeReport": true
              }
            }
          ],
          "Transitions": [
            {
              "Id": 0,
              "SourceActivityId": "published",
              "SourceOutcomeName": "Done",
              "DestinationActivityId": "email"
            }
          ]
        }
      ]
    }
  ]
}
```

## React in code with IReportEventHandler

`IReportEventHandler` (namespace `CrestApps.OrchardCore.Reports.Designer.Services`) has `RanAsync`, `ExportedAsync` and `PublishedAsync`; derive from `ReportEventHandlerBase` to override only some. `ReportEventContext` carries `Design`, `UserName`, `Source` (`ReportEventSource`: `Admin`, `Shared`, `Link`), `FilterValues`, and `RowCount`, `Format` or `VersionNumber`. Handlers run after the action; an exception in one is logged without failing the request or the others.

```csharp
using CrestApps.OrchardCore.Reports.Designer.Services;
using Microsoft.Extensions.Logging;

namespace MyModule.Reports;

public sealed class ExportAuditHandler : ReportEventHandlerBase
{
    private readonly ILogger _logger;

    public ExportAuditHandler(ILogger<ExportAuditHandler> logger)
    {
        _logger = logger;
    }

    public override Task ExportedAsync(ReportEventContext context)
    {
        _logger.LogInformation("{User} exported '{Report}' as {Format} from {Source}.",
            context.UserName, context.Design.DisplayText, context.Format, context.Source);

        return Task.CompletedTask;
    }
}
```

Register it with `services.AddScoped<IReportEventHandler, ExportAuditHandler>()` in a startup that requires `ReportsConstants.BuilderFeature`.
