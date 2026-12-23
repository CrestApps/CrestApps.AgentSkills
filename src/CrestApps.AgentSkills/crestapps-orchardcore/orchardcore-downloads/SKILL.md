---
name: orchardcore-downloads
description: Skill for the CrestApps Orchard Core Digital Downloads commerce module. Covers the DigitalFilesPart, the private protected file area IProtectedFileStore<DigitalDownloadFiles> (formerly IDigitalFileStore) under the tenant App_Data scanned through the Orchard Core file creation pipeline, DownloadEntitlement records granted when an order is paid and revoked on cancel or full refund, signed expiring download links with a download limit, DownloadSettings, order page and confirmation email sections, and the DigitalFiles recipe step. Use this skill when requests mention Orchard Core digital downloads, selling ebooks or files, download links, download limits, or digital product delivery. Strong matches include CrestApps.OrchardCore.Downloads, DigitalFilesPart, IProtectedFileStore, DigitalDownloadFiles, DownloadEntitlement, DownloadService, DownloadSettings, DownloadOrderEventHandler, DownloadEmailSectionProvider, ManageDigitalDownloads and DigitalFiles.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core Digital Downloads - Prompt Templates

## Deliver Digital Products

You are an Orchard Core expert. Generate accurate setup, recipes and extension guidance for the CrestApps Digital Downloads module, which keeps a product's files privately, grants them to buyers when an order is paid, and serves them through signed, expiring links.

### Guidelines

- Install `CrestApps.OrchardCore.Downloads` (or the `CrestApps.OrchardCore.Cms.Core.Targets` bundle) in the web/startup project.
- Enable `CrestApps.OrchardCore.Downloads`. It depends on `CrestApps.OrchardCore.Commerce`, `CrestApps.OrchardCore.Products`, `CrestApps.OrchardCore.Orders` and `OrchardCore.Contents`. Selling also needs Carts and `CrestApps.OrchardCore.Checkout` with a payment provider (see `orchardcore-products`, `orchardcore-checkout` and `orchardcore-payments`).
- Enable `CrestApps.OrchardCore.Customers` so a guest's Contact step asks for the email the links go to (see `orchardcore-customers`).
- Never put sellable files in the media library. Files go to the protected file area `IProtectedFileStore<DigitalDownloadFiles>`, which no URL serves.
- Enable an antivirus feature such as `OrchardCore.Antivirus.ClamAV` to scan uploads. Uploads run through Orchard Core's `FileCreationService` and every `IFileEventHandler` (see `orchardcore-file-upload-security` and `orchardcore-antivirus`).
- Set the site's **Base URL** so links in emails work outside a request.
- Orders and carts are covered by `orchardcore-orders` and `orchardcore-carts`; the shared Commerce menu and storefront account by `orchardcore-commerce`.
- All recipe JSON must be wrapped in `{ "steps": [...] }`.
- All C# classes must use the `sealed` modifier, except View Models.

### Feature and Services

| Item | Value |
|---|---|
| Feature ID | `CrestApps.OrchardCore.Downloads` |
| Content part | `DigitalFilesPart` (`Files`, `DownloadLimit`, `LinkLifetimeDays`) |
| File store | `IProtectedFileStore<DigitalDownloadFiles>` (`CrestApps.OrchardCore.FileStorage`: `SaveAsync`, `FindAsync`, `OpenAsync`, `DeleteAsync`, returning `ProtectedFile`), registered with `services.AddProtectedFileArea<DigitalDownloadFiles>(DownloadsConstants.StoreFolder)`; area folder `DigitalFiles/{fileId}/{fileName}`, under `App_Data/Sites/{tenant}` by default or in Azure Blob Storage (below). `IDigitalFileStore`, `DigitalFileStore` and `StoredDigitalFile` were removed; stored files are unchanged |
| Entitlements | `DownloadEntitlement` in collection `Downloads`, `DownloadEntitlementIndex` |
| Service | `DownloadService` (`GrantLineAsync`, `ListAsync`, `CreateUrlAsync`, `ResolveAsync`, `RecordDownloadAsync`, `RevokeLineAsync`, `RevokeOrderAsync`, `RevokeAsync`, `ResetAsync`) |
| Site settings | `DownloadSettings` (group `downloads`, **Settings > Commerce > Downloads**): `DownloadLimit` 5, `LinkLifetimeDays` 30 |
| Order seams | `DownloadOrderEventHandler` (`OrderLineGrantHandlerBase<DigitalFilesPart>`), `IOrderEmailSectionProvider`, `OrderDownloadsDisplayDriver` |
| Permission | `ManageDigitalDownloads` ("Manage digital files and downloads"; Administrator, Store manager), also guards the settings group |
| Recipe step | `DigitalFiles` (needs `OrchardCore.Recipes.Core`) |
| Report | **Downloads** under **Reports > Commerce** and the **Digital downloads** dashboard widget (with `CrestApps.OrchardCore.Reports`) |
| Report Builder | **Downloads** data source (`Downloads`) with `DownloadEntitlements` (`ManageDigitalDownloads`; file store ids and links never exposed); recipe `DownloadsReportBuilderReports` adds an editable copy to the **Store** group |
| Sample recipe | Digital downloads sample: a Digital Product type, two ebooks with PDFs, an Ebooks listing, coupons WELCOME10 and EBOOKS5 |

## The Part and Settings

`DigitalFilesPart.Files` holds `DigitalFile` items (`FileId`, `FileName`, `Size`). `DownloadLimit` and `LinkLifetimeDays` override the site settings when set; `0` means no limit or links that never expire.

The part editor uploads each file straight to the store through `POST /Admin/downloads/files/upload` (up to 1 GB, `ManageDigitalDownloads`), then saving the product keeps the ids the store knows. `GET /Admin/downloads/files/{fileId}` opens a stored file for staff. Removing a file from a product does not delete it, so past orders keep their downloads.

When an `IFileEventHandler` refuses a file, or the scanner cannot be reached, nothing is kept and the upload answers `400` with the reason.

## Storing Files in Azure Blob Storage

A scaled-out site (several App Service instances or containers) or a container without persistent `App_Data` must keep protected files in one shared store. Enable **Protected Files - Azure Blob Storage** (`CrestApps.OrchardCore.ProtectedFiles.Azure`, no dependencies, no admin screen): every protected file area (digital downloads, and Learning's packages, coursework, xAPI attachments, evidence and QTI feedback images) moves to one blob container, each area in a folder of its own below `BasePath`. Configure the `CrestApps:ProtectedFiles:AzureBlobStorage` shell section in the web project's `appsettings.json`:

```json
{
  "OrchardCore": {
    "CrestApps": {
      "ProtectedFiles": {
        "AzureBlobStorage": {
          "ConnectionString": "",
          "ContainerName": "protected-files",
          "BasePath": "{{ ShellSettings.Name }}",
          "CreateContainer": true
        }
      }
    }
  }
}
```

| Setting | Notes |
|---|---|
| `ConnectionString`, `ContainerName` | Required. Without either, the feature logs an error and files stay in `App_Data`. `ContainerName` supports Liquid (`protected-files-{{ ShellSettings.Name }}` for a container per tenant) |
| `BasePath` | Optional folder in the container, Liquid supported; areas sit below it, such as `Contoso/DigitalFiles` |
| `CreateContainer` | Default `true`: created at tenant start, without public access |
| `RemoveContainer`, `RemoveFilesFromBasePath` | Remove the container, or only the `BasePath` contents (shared container), when the tenant is deleted |

Files already in `App_Data` are not moved: copy each area folder to the container first, keeping the layout (`App_Data/Sites/Contoso/DigitalFiles/{id}/{file}` becomes `{BasePath}/DigitalFiles/{id}/{file}`, AzCopy per area). Keep the container private: downloads are served only by `/downloads/{token}` after the entitlement check. A module's own area follows the tenant's storage automatically once registered with `AddProtectedFileArea<TArea>(folder)`; `ProtectedFileAreaStore` (registered through `AddTenantFileStore`) is the seam to keep every area in another `IFileStore`.

## Granting and Revoking

`DownloadOrderEventHandler` derives from `OrderLineGrantHandlerBase<DigitalFilesPart>` (Orders.Core), which reads each line's files from the product version the order bought (`IContentManager.GetPurchasedAsync(line)`), so editing the product later does not change what a buyer gets:

- **Paid**: `DownloadService.GrantLineAsync(order, line, part)`, called for each line with a `DigitalFilesPart`, creates one entitlement per file of the line's product, from the product version that was bought, inside the checkout's unit of work so the confirmation email can carry the links. Granting again adds only what is missing.
- **Canceled**: revokes the order's entitlements.
- **Refunded**: revokes only once the order is refunded in full.

From the order's admin page, staff can **Take back** one file (`DownloadsRevoke`) or **Give downloads back** (`DownloadsReset`), which resets the count, extends the link by the site lifetime and restores a revoked right.

## Links

- A link is `/downloads/{token}` (route `DigitalDownload`). The token is the entitlement id protected with data protection purpose `CrestApps.OrchardCore.Downloads.Link`, so links can be shown again; validity is decided by the entitlement.
- Opening a link shows a **Download** button. The download is a `POST`, so mail link scanners never use up a download.
- `RecordDownloadAsync` counts under a lock per entitlement.
- A dead link answers `410` (expired, used up, canceled or refunded), or `404` when it names nothing.

Buyers see their links on their order page, in the confirmation email (**Your downloads**, through `DownloadEmailSectionProvider`) and on `account/downloads` (`AccountDownloads`).

## Ship Files with a Recipe

Each file names its product and gives its bytes as `Base64`, or `Text` for a small text file, up to 10 MB. A product that already has a file of that name keeps it, so rerunning adds nothing. Place the step after the `Content` step that creates the products.

```json
{
  "steps": [
    {
      "name": "DigitalFiles",
      "Files": [
        { "ProductId": "4dgtlprod0trailguide00000a", "FileName": "trail-field-guide.pdf", "Base64": "JVBERi0xLjQK..." },
        { "ProductId": "4dgtlprod0notes0000000000a", "FileName": "read-me.txt", "Text": "Thanks for buying." }
      ]
    }
  ]
}
```

A product type for downloads uses `ProductPart` with product type `Digital` plus `DigitalFilesPart`. An order of digital products only has no shipping step.

## Extending

- Add a section to the order confirmation email from another module by implementing the Orders `IOrderEmailSectionProvider` seam, as `DownloadEmailSectionProvider` does.
- Grant other entitlements on payment by deriving from `OrderGrantHandlerBase`, or `OrderLineGrantHandlerBase<TPart>` (implement `GetGrantedLineIdsAsync`, `GrantLineAsync`, `RevokeLineAsync`) when the grant comes from a product part; both handle paid, canceled and full-refund events.
- Resolve `DownloadService` to list or revoke an order's entitlements from custom code instead of writing to the `Downloads` collection.

## AI Tools

With Orchard Core AI Agent (`CrestApps.OrchardCore.AI.Agent`) on, these tools can be ticked on an AI profile, an agent or a chat interaction, and the ones that ask for no approval on the MCP server. Each needs the permission of the matching admin action, checked for the person chatting on every call; `*` marks the ones that ask for approval.

- `listOrderDownloads`, `setOrderDownloadAccess`

The ready-made `orders-agent` agent uses them, and a role needs **Access AI agent - *agent name*** to reach it in a chat.

See `orchardcore-ai-tools` and `orchardcore-ai-agent`.

## Troubleshooting

| Symptom | Check |
|---|---|
| Upload answers `400` | An `IFileEventHandler` (antivirus) refused the file or the scanner is unreachable |
| No links in the confirmation email | The order must be paid; the product version bought must have files |
| Email links point to the wrong host | Set the site **Base URL** |
| Link answers `410` | The entitlement expired, was used up, or the order was canceled or fully refunded. Use **Give downloads back** |
| Guest gets no links | Enable Customers so checkout collects the guest's email |
| `DigitalFiles` step error | The product must exist (run after `Content`), bytes must be valid base64 and at most 10 MB |
| Files missing on some instances | Protected files are in each instance's `App_Data`; enable **Protected Files - Azure Blob Storage** and copy the existing files to the container |
| Azure feature on but files still local | `ConnectionString` or `ContainerName` missing; see the log |
