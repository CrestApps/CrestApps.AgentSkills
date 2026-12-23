---
name: orchardcore-content-transfer
description: Skill for bulk content import and export in Orchard Core with CrestApps Content Transfer. Covers CSV and Excel formats, the OpenXml and Azure Blob Storage features, ContentImportOptions, BackgroundWork pacing, Redis locks, per-type permissions, the stalled-row watchdog, queued exports, telemetry, import targets that are not content types, rows of several content types, import-only formats, and extension points such as IContentImportHandler, IContentImportRowFilter, IContentTransferFileFormatProvider, IContentTransferRecordImporter and IContentImportRowTypeProvider. Use this skill when requests mention Orchard Core bulk import, bulk export, CSV or Excel content transfer, importing records that are not content items, an import stuck in Processing, or large file uploads. Strong matches include CrestApps.OrchardCore.ContentTransfer, CrestApps.OrchardCore.ContentTransfer.OpenXml, ContentTransferPermissions, ContentImportOptions, IContentTransferImportTarget and ContentTransferImportBatch.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Content Transfer

## Configure bulk import and export

You are an Orchard Core expert. CrestApps Content Transfer bulk imports and exports content items through pluggable file formats. The base feature supports CSV; OpenXml adds `.xlsx`; Azure Blob Storage keeps the transfer files in a shared container for scaled-out sites.

### Guidelines

- Install `CrestApps.OrchardCore.ContentTransfer` (and optionally `.OpenXml`, `.Azure`) in the web or startup project.
- The base feature depends on Orchard Core `OrchardCore.Resources` (for `bootstrap-select`) and `CrestApps.OrchardCore.Resources`.
- Legacy `.xls` is not supported; OpenXml handles `.xlsx`.
- Every content type takes part by default. `ContentTypeTransferSettings.AllowBulkImport` and `AllowBulkExport` (**Allow bulk import** / **Allow bulk export** on the type) default to `true`.
- Download the template for a type rather than hand-authoring columns; it reflects the registered handlers.
- Imports save drafts unless **Publish imported content** is checked. A row with an existing `ContentItemId` updates a new latest version; `ContentItemVersionId` is exported for reference and ignored on import.
- Validation runs through `IContentManager.ValidateAsync()`. Rejected rows download in the original format while that format is enabled.
- A cell that holds only the text `NULL` (any case, surrounding spaces ignored), as database and spreadsheet exports write a missing value, is read as an empty cell, so handlers skip it instead of storing the word.
- A handler that cannot import a row calls `context.Fail(reason, category)`; throwing only logs the error and the row is still saved.
- Import records that are not content items through an import target (`IContentTransferRecordImporter`, registered with `services.AddContentTransferImportTarget<T>()`), never by faking a content type. Its name must contain a dot and its own `AuthorizeAsync` is the only permission check.
- Exports above `ExportQueueThreshold`, or with options that set `ExportRequest.RequiresQueue`, are queued; smaller ones stream directly. Enable `OrchardCore.Notifications` for the built-in completion notification.
- On more than one instance, enable `OrchardCore.Redis.Lock`, store files in Azure Blob Storage, and keep session affinity for chunked uploads (or share the temp directory).

### Feature overview

| Feature ID | Purpose |
|---|---|
| `CrestApps.OrchardCore.ContentTransfer` | CSV import and export, **Content > Import** and **Content > Export**, background processing |
| `CrestApps.OrchardCore.ContentTransfer.OpenXml` | Excel `.xlsx` reader and writer |
| `CrestApps.OrchardCore.ContentTransfer.Azure` | Stores import and export files in Azure Blob Storage |

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "CrestApps.OrchardCore.ContentTransfer",
        "CrestApps.OrchardCore.ContentTransfer.OpenXml"
      ],
      "disable": []
    }
  ]
}
```

### Permissions

`ContentTransferPermissions` (namespace `CrestApps.OrchardCore.ContentTransfer`) declares descriptions with `LocalizationSource`. The four non-typed permissions go to **Administrator** by default.

| Permission | Grants |
|---|---|
| `ListContentTransferEntries` | **Content > Import** menu and the **Bulk import** list |
| `DeleteContentTransferEntries` | Deleting entries (implies list) |
| `ImportContentFromFile` | Importing any type, templates, error files, pause and resume |
| `ImportContentFromFile_{ContentType}` | The same for one type (implied by `ImportContentFromFile`) |
| Target's own permission | Importing into a non-content import target (`IContentTransferImportTarget.AuthorizeAsync`); `ImportContentFromFile` does not grant it |
| `ExportContentFromFile` | **Content > Export** menu and exporting any type |
| `ExportContentFromFile_{ContentType}` | The same for one type (implied by `ExportContentFromFile`) |

Listing alone deletes nothing: `ListContentTransferEntries` is implied by `DeleteContentTransferEntries`, never the other way round. (They were declared the wrong way round in earlier 3.0 previews, so a role that could list entries could also delete them; a role that should remove entries now needs **Delete content transfer entries**.)

Build a typed permission with `ContentTransferPermissions.CreateDynamicPermission(ContentTransferPermissions.ImportContentFromFileOfType, "Product")`.

## Import processing

1. An upload is stored through `IContentTransferFileStore` as a **Pending** `ContentTransferEntry` and processing starts immediately. The **Imported files processor** background task (`ImportFilesBackgroundTask`, schedule `* * * * *`, every minute) picks up pending entries and resumes imports a restart interrupted or that stalled. Every run, including one started from the admin, is linked to the host stopping, so a shutdown does not mark the import failed.
2. One run works on an import at a time under a lock named after the entry. The lock lasts 30 minutes, so a run reads rows for at most 15 minutes, saves progress after the batch in flight, and the import continues under a fresh lock.
3. A watchdog names any row slower than a minute in a warning, abandons a row still running after 10 minutes or a run past 28 minutes (releasing the lock), and skips a row that stops two runs, listing it in the error file. An abandoned run cannot save progress later.
4. A run that fails with an unexpected error (for example a database timeout) does not fail the import: the same run retries it after a pause growing from 15 seconds to two minutes, up to five times, then leaves it to the next scheduled run. The import is marked **Failed** only after the same row failed three runs in a row with no progress between them.
5. Statuses: **Pending**, **Processing**, **Paused**, **Deleting**, **Completed**, **Completed with errors**, **Failed**. A **Processing** entry with no saved progress for 10 minutes is stalled; **Resume import** continues paused, failed, pending and stalled imports from the last saved batch, and reports when a run is still working.
6. Deleting an entry removes it and its file in the background; it never deletes imported content.
7. An export a stopping host interrupted is not stored as completed with a partial file; it starts over on the next run. A notification that cannot be sent no longer marks a completed export as failed.

`ContentTransferEntry` documents are indexed by `ContentTransferEntryIndex`, declared `.ExclusiveToDocumentType().SingleRecordPerDocument()`.

The admin lists use Orchard Core's `AdminList` standard (List or Grid layout, filters in the toolbar); see the framework `orchardcore-admin-lists` skill for customizing rows.

## Configuration

All values are read from the tenant shell configuration (`OrchardCore:CrestApps:ContentTransfer` in the root `appsettings.json`, or `CrestApps:ContentTransfer` in `App_Data/Sites/{Tenant}/appsettings.json`). Restart the tenant after changing them.

```json
{
  "OrchardCore": {
    "CrestApps": {
      "ContentTransfer": {
        "ImportBatchSize": 100,
        "ExportBatchSize": 200,
        "ExportQueueThreshold": 500,
        "MaxUploadFileSize": 1073741824,
        "MaxUploadChunkSize": 26214400,
        "TemporaryFileLifetime": "01:00:00"
      },
      "BackgroundWork": {
        "Pacing": {
          "DatabaseShare": 0.25,
          "MaxPause": "00:00:30"
        }
      }
    }
  }
}
```

| `ContentImportOptions` | Default | Meaning |
|---|---|---|
| `ImportBatchSize` | 100 | Rows per import batch |
| `ExportBatchSize` | 200 | Items per export batch |
| `ExportQueueThreshold` | 500 | Item count above which an export is queued |
| `MaxUploadFileSize` | 1 GB | Total upload size in bytes (64-bit, can exceed 1 GB); `0` disables the check |
| `MaxUploadChunkSize` | 25 MB | Chunk size per request; `0` disables chunking |
| `TemporaryFileLifetime` | 1 hour | Retention of unfinished chunked uploads |

`BackgroundWorkPacingOptions` (`CrestApps:BackgroundWork:Pacing`) paces imports and Local DNC list work: after each batch the job pauses in proportion to how long the batch took. `DatabaseShare` (0.05 to 1, `1` disables pacing) and `MaxPause` cap it. Batches from all tenants take turns on one in-memory gate per instance; a batch waiting more than five minutes runs anyway.

Environment variable form: `OrchardCore__CrestApps__ContentTransfer__MaxUploadFileSize=5368709120`.

### Hosting and proxy limits

The module raises the Kestrel request-body limit for the import endpoint to one chunk plus overhead. Two layers enforce limits before the app runs, and the default 25 MB chunk stays below both:

- IIS request filtering (`maxAllowedContentLength`, about 28.6 MB by default). Raise it in `web.config` only if you raise `MaxUploadChunkSize` to `30000000` or more.
- Reverse proxies (Nginx `client_max_body_size`, Apache `LimitRequestBody`) must allow one chunk plus overhead.

With chunking disabled every layer must accept the whole file in one request.

### Scaled-out sites and Azure Blob Storage

Files default to `App_Data/Sites/{tenant}/Temp` on local disk, which other instances cannot read and containers lose on restart. Enable `CrestApps.OrchardCore.ContentTransfer.Azure` and configure `CrestApps:ContentTransfer:AzureBlobStorage`:

```json
{
  "OrchardCore": {
    "CrestApps": {
      "ContentTransfer": {
        "AzureBlobStorage": {
          "ConnectionString": "",
          "ContainerName": "content-transfer-{{ ShellSettings.Name }}",
          "BasePath": "",
          "CreateContainer": true,
          "RemoveContainer": true
        }
      }
    }
  }
}
```

- `ConnectionString` and `ContainerName` are required. When either is missing the feature logs an error and local storage keeps serving files.
- `ContainerName` and `BasePath` accept Liquid with `ShellSettings`. Use a container per tenant (with `RemoveContainer`), or a shared container with `BasePath` `{{ ShellSettings.Name }}` and `RemoveFilesFromBasePath` instead of `RemoveContainer`.
- Resolved container names are lowercased and must be valid Azure names (3 to 63 lowercase letters, digits and single hyphens); a tenant name with an underscore fails.
- Existing local files are not moved. Let running imports finish first.

Also enable `OrchardCore.Redis.Lock` so two instances never import the same file, and keep session affinity (or point `OrchardCore:TempDirectory:Path` at a shared mount) so all chunks of an upload reach one instance.

### Telemetry

The module emits OpenTelemetry traces and metrics on the meter and activity source `CrestApps.OrchardCore.ContentTransfer` (`ContentTransferDiagnostics`, namespace `CrestApps.OrchardCore.ContentTransfer.Telemetry`). Instruments are named `crestapps.contenttransfer.*` (for example `import.duration`, `import.rows`, `import.rows.skipped`, `import.stalled_rows`, `upload.size`, `export.duration`, `export.rows`) and carry bounded tags such as `content_type`, `format`, `outcome` and `reason`; ids, file names and row data go on spans and logs only. A row filter's `SkipReasonCode` (snake_case, never localized) labels skipped rows. Subscribe with the `CrestApps.OrchardCore.*` source wildcard.

## Import targets and multi-type rows

- **Import targets.** `IContentTransferImportTargetResolver.FindAsync(name)` returns a `ContentTypeImportTarget` for a content type that allows bulk import, or a registered `IContentTransferRecordImporter` (for example the Skills module's skills and frameworks, or Mailing Lists' members, `MailingLists.MailingListMember`). A record importer gets each batch as a `ContentTransferImportBatch` of `ContentTransferImportRow`s, saves them to its own store and calls `row.Fail(error, category)` for rows it rejects. Its import page is `/Admin/import/contents/{Name}`, and the Bulk Import list's **Import** menu offers the targets the user may import.
- **Rows of several types.** `IContentImportRowTypeProvider` lets one file create items of related types; each row names its type in the `ContentType` column (`ContentTransferColumns.ContentType`). Allowed types are kept in `ImportContentOptionsPart.RowContentTypes` at upload.
- **Import-only formats.** `IContentTransferFileFormatProvider.CanExport`, `CanImport(contentType)` and `DescribeImport(contentType)` (default `true`, `true`, `null`) let a format read only, or only for some types, as the Learning QTI `.zip` and `.xml` formats do.

## Extend the pipeline

`IContentImportManager.GetColumnsAsync()` gathers columns from registered handlers, the selected `IContentTransferFileFormatProvider` reads or writes the file, and handlers map rows. Read [references/extensibility.md](references/extensibility.md) for complete examples.

| Extension point | Use it for | Registration |
|---|---|---|
| `IContentImportHandler` | Content-item-level columns (`GetColumnsAsync`, `ImportAsync`, `ExportAsync`) | `services.AddScoped<IContentImportHandler, T>()` |
| `IContentPartImportHandler` | Columns owned by a part | `services.AddContentPartImportHandler<TPart, THandler>()` |
| `StandardFieldImportHandler` / `IContentFieldImportHandler` | Columns of a field (`{Part}_{Field}_{Property}`) | `services.AddContentFieldImportHandler<TField, THandler>()` |
| `IContentImportRowFilter` | Skip rows before mapping (`InitializeAsync`, `PrepareBatchAsync`, `ShouldSkipRowAsync`) | `services.AddScoped<IContentImportRowFilter, T>()` |
| `IContentTransferFileReaderTransformer` | Read another system's layout (for example Shopify product exports) | `services.AddScoped<IContentTransferFileReaderTransformer, T>()` |
| `IContentTransferFileFormatProvider` | Another file format | `services.AddSingleton<IContentTransferFileFormatProvider, T>()` |
| `IDisplayDriver<ExportRequest>` | Extra options on the export form | `services.AddScoped<IDisplayDriver<ExportRequest>, T>()` |
| `IContentExportBatchHandler` | Preload data for a page of exported items | Forward from the same scoped handler instance |
| `IContentTransferNotificationHandler` | Notify when a queued export completes | `services.AddScoped<IContentTransferNotificationHandler, T>()` |
| `IContentTransferRecordImporter` | Import records that are not content items | `services.AddContentTransferImportTarget<T>()` in a startup with `[RequireFeatures(ContentTransferConstants.Feature.ModuleId)]` |
| `IContentImportRowTypeProvider` | Rows of several related content types in one file | `services.AddSingleton<IContentImportRowTypeProvider, T>()` |

`AddContentPartImportHandler` and `AddContentFieldImportHandler` live in namespace `CrestApps.OrchardCore.ContentTransfer`; `StandardFieldImportHandler` in `CrestApps.OrchardCore.ContentTransfer.Handlers`. Built-in handlers cover `TitlePart`, `HtmlBodyPart`, `MarkdownBodyPart`, common fields and taxonomy fields (`{Part}_{Field}_Terms` by name, or `{Part}_{Field}_TermContentItemIds`).

Omnichannel Management contributes contact-specific import options (duplicate phone filtering, lead country, DNC checks) and an export **CRM last activity** section; see the `orchardcore-omnichannel-management` skill.

## AI tools

With `CrestApps.OrchardCore.AI.Agent` on, these tools can be ticked on an AI profile. The rule in the last column is checked before every call, and ticking a tool gives nobody its permission. Destructive, External and Security tools, and those marked "asks", wait for the person to allow the call. See `orchardcore-ai-tools`.

| Tool | What it does | Kind | Who may call it |
| --- | --- | --- | --- |
| `deleteContentTransferEntry` | Deletes an entry and its stored file in the background after the reply. | Destructive | `DeleteContentTransferEntries` |
| `getContentTransferEntry` | Returns one entry with its progress, its first 50 failed rows with their errors, and the download link of a completed export. | Read | the permission of that import, or the owner of that export |
| `listContentTransferEntries` | Lists bulk imports, or the user's own exports, with status, file, progress, author and dates, filtered by status, newest first. | Read | the permission of the import or export list |
| `listContentTransferTypes` | Lists the content types that can be bulk imported or exported, the file formats enabled, and the import and export columns of one content type. | Read | may import and export every type it lists |
| `setContentImportState` | Pauses a processing import, or resumes a pending, paused or failed one; the Imported files processor continues it within about a minute. | Write | the permission of that import, or the owner of that export |

Upload and export files on the admin pages; the tools follow and manage the entries.

## Upgrading from 2.x

- Admin lists render through Orchard Core's `AdminList` shape. `ContentTransferEntryDisplayDriver` places the row shapes (`ContentTransferEntry_Checkbox_SummaryAdmin`, `ContentTransferEntry_Fields_SummaryAdmin`, ...) for both the `SummaryAdmin` (List) and `SummaryAdminGrid` (Grid) display types. A custom driver that adds a shape to these rows must give it a `SummaryAdminGrid` location too, and overrides of the old list markup must be redone.
- The module depends on `OrchardCore.Resources` because `crestapps-bootstrap-select` was removed in favor of Orchard Core's `bootstrap-select`.
- Imports are supervised by a watchdog and lock slices, so an import stuck on one row no longer holds the lock until a restart. A DNC registry timeout now skips the row instead of ending the run.
- **Breaking:** `IContentImportHandler.GetColumns` is now `GetColumnsAsync` and returns `Task<IReadOnlyCollection<ImportColumn>>`; return fixed columns through `Task.FromResult`. `IContentPartImportHandler` and `IContentFieldImportHandler` keep the synchronous `GetColumns`.
- Admin create, edit and import forms render their buttons in Orchard Core's sticky bottom action bar (`<div class="action-bar-bottom">`) instead of an `ocat-wrapper` row; theme overrides and UI tests that look for the old row must update.
- New in 3.0: the Azure Blob Storage feature, `BackgroundWork:Pacing`, `IContentExportBatchHandler`, `ExportRequest` export options, `ContentExportContext.Exclude`, and `IContentTransferFileReaderTransformer`.
- Permission descriptions use `LocalizationSource`.
- Since the 3.0 previews: import targets (`IContentTransferImportTarget`, `IContentTransferRecordImporter`, `IContentTransferImportTargetResolver`), `IContentImportRowTypeProvider` and `ContentTransferColumns`, `ContentImportContext.Fail`, `ContentImportRowFilterContext.SkipReasonCode`, the optional `CanExport`, `CanImport` and `DescribeImport` format members, OpenTelemetry instruments, and `.ExclusiveToDocumentType().SingleRecordPerDocument()` on `ContentTransferEntryIndex`.

## Troubleshooting

- `.xlsx` missing from the pickers: enable the OpenXml feature and install its package in the web project.
- A content type is missing: `AllowBulkImport` or `AllowBulkExport` is off, or the user lacks the typed permission.
- An import stays **Processing**: check the log for the watchdog warnings and the lock (each run logs where it started, stopped and why); with several instances, enable Redis locks. Use **Resume import** after 10 minutes without progress.
- The word `NULL` ended up in imported items: that was the behavior before `NULL` cells were read as empty; re-import the affected rows.
- *The import file no longer exists*: files were on a local disk another instance or a restarted container cannot read; use Azure Blob Storage.
- Every row was created twice: two instances imported the same file without a shared lock.
- Uploads fail with IIS `404.13`: lower `MaxUploadChunkSize` below `30000000` or raise `maxAllowedContentLength`.
- Parsing success does not bypass validation; read the rejected-rows file.
- A handler threw but the row was still imported: call `context.Fail(...)` instead of throwing.
- A custom import target is not offered: its `Name` has no dot, its startup does not require the Content Transfer feature, or `AuthorizeAsync` refuses the user.
- A format is missing for one content type: its provider's `CanImport(contentType)` returns `false`; an import-only format (`CanExport = false`) never appears in exports or templates.
