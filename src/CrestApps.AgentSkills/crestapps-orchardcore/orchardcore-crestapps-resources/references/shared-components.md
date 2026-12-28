# Shared pickers, shapes and confirm buttons

The Resources feature ships these besides the resource manifest. All are used by name from any module that depends on `CrestApps.OrchardCore.Resources`.

## File drop input (`FileDropInput` shape)

A file picker that takes dropped, pasted or browsed files. Files add up across picks, duplicates are kept once, and each file is listed with its size and a remove button. Files stay in the form's own `<input type="file">`, so they post under `InputName` like a plain input; without script the plain input shows. The shape requires the `file-drop` script and style itself.

```cshtml
@await DisplayAsync(await New.FileDropInput(InputName: "files", InputId: "ticket-files", Accept: ".pdf,image/*", Target: "form"))
```

| Property | Purpose |
|---|---|
| `InputName` | Required. Name the files post under |
| `InputId` | Input id for `<label for>`; defaults to the name with dots replaced by underscores |
| `Multiple` | Default `true`; `false` replaces the chosen file |
| `Accept` | `accept` attribute; dropped or pasted files that do not match are left out with a message. Validate on the server too |
| `Compact` | One-line zone, for reply boxes |
| `Target` | CSS selector (resolved with `closest()`) of a surrounding area that also takes drops and pastes, for example `form` |
| `Text`, `Hint`, `CssClass`, `Disabled` | Display options |

The script raises `filedrop:change` on the input with `detail.files`; call `CrestAppsFileDrop.initializeAll(root)` for pickers added later.

## E-mail HTML editor (`EmailHtmlEditor` shape)

The one editor of an HTML e-mail body with Liquid, such as a newsletter or a campaign. The body is in Orchard Core's Monaco editor in its Liquid language (HTML completion always, Liquid filters and tags while `OrchardCore.Liquid` is on), and the preview is the e-mail as the owning module renders it, in an `<iframe sandbox="">` filled through `srcdoc`, so nothing in the e-mail runs script or reaches the admin page. A toolbar switches **Code**, **Side by side** (default at 992 px and wider) and **Preview**, and **Desktop** or **Mobile** widths. The body posts from a plain textarea under `InputName`, which is all that shows without script; Monaco is read-only inside a disabled fieldset. The shape requires the `email-html-editor` script and style, `monaco`, and `liquid-intellisense` when it is registered. Marketing campaigns are the reference (`orchardcore-marketing`). Don't write another textarea with a preview, another code editor or another preview frame for an e-mail body.

```cshtml
@await DisplayAsync(await New.EmailHtmlEditor(
    InputName: Html.NameFor(m => m.Body).ToString(),
    InputId: Html.IdFor(m => m.Body).ToString(),
    Value: Model.Body,
    PreviewUrl: Url.Action("Preview", "NewsletterAdmin", new { area = "MyCompany.OrchardCore.Newsletters" }),
    PostFields: $"{Html.NameFor(m => m.Subject)}"))
```

| Property | Purpose |
|---|---|
| `InputName` | Required. The name the body posts under |
| `InputId` | Textarea id for `<label for>`; defaults to the name with dots replaced by underscores |
| `Value` | The body |
| `PreviewUrl` | The owning module's preview endpoint; without it only the code editor shows |
| `PostFields` | Names of other form fields the preview needs (the subject, an audience), separated by spaces; a change to one refreshes the preview |
| `Rows`, `Disabled` | Textarea rows (14 by default) and a disabled textarea |

Keep the validation `<span>` and hints in your view under the shape; the shape draws no card, so it is safe inside a card placed by a display driver. Depend on `ResourcesConstants.Feature.Area` (and `OrchardCoreFeatureIds.Liquid` for Liquid bodies).

**The preview endpoint.** 400 ms after the last change the script posts `body`, the `PostFields` values and the form's antiforgery token to `PreviewUrl`, and shows only the latest answer. Only the owning module knows the e-mail's Liquid values, so it renders:

- an `[HttpPost]` admin action that authorizes the same permission as the editor;
- validates the Liquid with `ILiquidTemplateManager.Validate(text, out var errors)` and answers `400` with `{ "errors": ["…"] }` (never a 500, also for a render-time exception);
- renders through the same method the real e-mails use, for a made-up recipient (never a real customer, member or user) and with a placeholder unsubscribe link rather than a signed one;
- answers `{ "subject": "…", "html": "…" }` with `Json(...)`.

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrchardCore.Admin;
using OrchardCore.Liquid;

namespace MyCompany.OrchardCore.Newsletters.Controllers;

[Admin]
public sealed class NewsletterAdminController : Controller
{
    private readonly IAuthorizationService _authorizationService;
    private readonly ILiquidTemplateManager _liquidTemplateManager;
    private readonly NewsletterRenderer _renderer;

    public NewsletterAdminController(IAuthorizationService authorizationService, ILiquidTemplateManager liquidTemplateManager, NewsletterRenderer renderer)
    {
        _authorizationService = authorizationService;
        _liquidTemplateManager = liquidTemplateManager;
        _renderer = renderer;
    }

    [HttpPost]
    public async Task<IActionResult> Preview(string subject, string body)
    {
        if (!await _authorizationService.AuthorizeAsync(User, NewsletterPermissions.ManageNewsletters))
        {
            return Forbid();
        }

        if (!_liquidTemplateManager.Validate(subject ?? string.Empty, out var errors) ||
            !_liquidTemplateManager.Validate(body ?? string.Empty, out errors))
        {
            return BadRequest(new { errors });
        }

        try
        {
            // The same renderer the real e-mails use, for a made-up recipient and a placeholder unsubscribe link.
            var (renderedSubject, html) = await _renderer.RenderAsync(subject, body, NewsletterRecipient.Sample, unsubscribeUrl: "#unsubscribe");

            return Json(new { subject = renderedSubject, html });
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or FormatException)
        {
            return BadRequest(new { errors = new[] { exception.Message } });
        }
    }
}
```

`NewsletterRenderer`, `NewsletterRecipient` and `NewsletterPermissions` are your module's own types.

## Party picker (`PartyPicker` view component)

Picks people or organizations of one or more party kinds (users, contacts, customers, accounts, staff, any kind with a registered `IPartySource`; see `orchardcore-teams` for parties). Values are party references `Kind:Id`.

```cshtml
@await Component.InvokeAsync("PartyPicker", new
{
    name = Html.NameFor(m => m.Requester).ToString(),
    selectedValues = new[] { Model.Requester },
    kinds = new[] { "User", "Contact" },
    multiple = false,
    required = true,
})
```

Parameters: `name` (required), `selectedValues`, `kinds` (none means every kind the user may search), `multiple`, `buttonText`, `smallButton`, `required`. It searches `GET Admin/api/crestapps/parties/search?kinds=&query=` (route `CrestApps.Parties.Search`), which keeps only kinds whose registered search permission the user holds (403 when none), returns up to 30 items split across kinds, and adds the kind name as `secondaryText` when several kinds are searched.

## Record picker (`RecordPicker` view component)

Picks records of one kind (orders, assets, tickets, content items, any kind with a registered `IRecordSource`). Renders nothing when no source has the kind.

```cshtml
@await Component.InvokeAsync("RecordPicker", new
{
    name = Html.NameFor(m => m.RelatedRecord).ToString(),
    kind = "Content",
    selectedValues = new[] { Model.RelatedRecord },
    valueType = "reference",
})
```

- `valueType`: `id` (default) stores the record id; `reference` stores `Kind:Id` (`RecordRef`) for a field that holds records of any kind.
- Endpoint `GET Admin/api/crestapps/records/search?kind=&query=&valueType=` (route `CrestApps.Records.Search`): 404 for an unknown kind, 403 when `IRecordSource.CanSearchAsync` refuses, up to 30 `{ value, text, secondaryText, isEnabled }` items.
- With `OrchardCore.Contents` enabled, the module registers `ContentItemRecordSource` for kind `Content` (`RecordKinds.ContentItem`), searchable with `ListContent`.

Add a record kind (contracts in `CrestApps.OrchardCore.Records`, assembly `CrestApps.OrchardCore.Abstractions`):

```csharp
using System.Security.Claims;
using System.Text.Json.Serialization;
using CrestApps.OrchardCore.Records;
using OrchardCore.Localization;

namespace MyModule.Services;

public sealed class WarrantyRecordSource : IRecordSource
{
    private readonly IWarrantyStore _store;

    public WarrantyRecordSource(IWarrantyStore store)
    {
        _store = store;
    }

    public string Kind => "Warranty";

    [JsonIgnore]
    public LocalizationSource DisplayName => LocalizationSource.Create<WarrantyRecordSource>("Warranty");

    public Task<bool> CanSearchAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default)
        => _store.CanListAsync(user, cancellationToken);

    public Task<IReadOnlyList<RecordSummary>> SearchAsync(RecordSearch search, CancellationToken cancellationToken = default)
        => _store.SearchAsync(search.Text, search.Count, cancellationToken);

    public Task<IReadOnlyDictionary<string, RecordSummary>> GetSummariesAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default)
        => _store.GetSummariesAsync(ids, cancellationToken);
}
```

Register with `services.AddRecordSource<WarrantyRecordSource>()` (it also registers `IRecordDirectory`). `RecordSummary` has `Id`, `Title`, `Description` and `AdminUrl`. Implement `CanViewAsync(user, id)` too: features that link to a record of any kind, such as the owner of a child tenant, ask it before they show the record.

## Page sections (`PageSections` shape)

Renders the shapes of a record page's `Content` zone grouped into sections by their placement tab, as a side list on large screens and a scrolling row on small ones; the selected section is kept in the URL hash. The staff profile (see `orchardcore-staff`) and the account page use it.

- Register a section: `services.AddPageSection(pageName, name, LocalizationSource title, icon, position)` (namespace `CrestApps.OrchardCore.PageSections`). `PageSection.Title` is a `[JsonIgnore]` `LocalizationSource`.
- Place a shape in a section with `PageSectionPlacement.Location(section, position)` (`Content:{position}#{section}`).
- Shape properties: `Zone`, `Page`, `DefaultSection` (default `Overview`), `KeyPrefix` (default `section-`) and `PageId` (default `page-sections`).

## Repeater (`crestapps-repeater`)

Gives a list edited in a form **Add** and **Remove** buttons, so an editor never draws blank rows. Render the saved rows and the template from one partial:

```cshtml
@{
    var prefix = Html.NameFor(m => m.Rates).ToString();
}

<div data-repeater>
    <div class="table-responsive position-relative" data-repeater-table hidden="@(Model.Rates.Count == 0)">
        <table class="table table-sm align-middle">
            <thead>
                <tr>
                    <th scope="col">@T["Rate"]</th>
                    <th scope="col"><span class="visually-hidden">@T["Actions"]</span></th>
                </tr>
            </thead>
            <tbody data-repeater-rows>
                @for (var i = 0; i < Model.Rates.Count; i++)
                {
                    <partial name="_RateRow" model="new RateRowEditor(prefix, i.ToString(CultureInfo.InvariantCulture), Model.Rates[i])" />
                }
            </tbody>
        </table>
    </div>
    <p class="text-muted" data-repeater-empty hidden="@(Model.Rates.Count > 0)">@T["No rates yet."]</p>
    <template data-repeater-template>
        <partial name="_RateRow" model='new RateRowEditor(prefix, "__KEY__", new RateRow())' />
    </template>
    <button type="button" class="btn btn-sm btn-secondary" data-repeater-add>@T["Add rate"]</button>
</div>

<script asp-name="crestapps-repeater" at="Foot"></script>
```

`_RateRow.cshtml`, where `RateRowEditor` is your own record of `Prefix`, `Key` and `Row`:

```cshtml
@model RateRowEditor

<tr data-repeater-row>
    <td>
        <input type="hidden" name="@(Model.Prefix).Index" value="@Model.Key" />
        <input type="number" step="any" name="@(Model.Prefix)[@Model.Key].Rate" value="@Model.Row.Rate?.ToString(CultureInfo.InvariantCulture)" class="form-control form-control-sm" aria-label="@T["Rate"]" />
    </td>
    <td class="text-end">
        <button type="button" class="btn btn-sm btn-outline-danger" data-repeater-remove aria-label="@T["Remove"]"><i class="fa-solid fa-trash" aria-hidden="true"></i></button>
    </td>
</tr>
```

- The model binder reads the keys in the `<prefix>.Index` fields, so keys need not be numbers or in order. Drop incomplete rows on the server.
- `data-repeater-title-source` (a select) and `data-repeater-title` name a row by the option chosen.
- `crestapps:repeater-added` and `crestapps:repeater-removed` bubble from the section with the row in `event.detail.row`. Call `window.crestAppsRepeater.init(root)` for content added later, and for a repeater nested in a new row (give the inner template's key its own token in the outer template).

## Signature pad (`SignaturePad` shape)

```cshtml
@await DisplayAsync(await New.SignaturePad(InputName: "DrawnSignature", Label: T["Draw your signature"].Value))
```

The drawing posts under `InputName` as a PNG data URL. Other values are `InputId`, `Value`, `Height` (80 to 400, 150 by default), `DescribedBy` and `Invalid`. The control raises a bubbling `signature:change` event. Waivers (`orchardcore-waivers`) and Surveys use it.

## Public forms (`PublicFormTrap` and `PublicFormChallenge` shapes)

For a form anonymous visitors post (namespace `CrestApps.OrchardCore.PublicForms`):

- Render `PublicFormTrap` in the form and answer a post whose `PublicFormTrap.FieldName` value is `PublicFormTrap.IsTrapped` as if it worked, without doing anything.
- Render `PublicFormChallenge`, and refuse the post unless every configured `IPublicFormChallenge` (`IsConfigured`) passes `VerifyAsync()`. With `OrchardCore.ReCaptcha` on and its keys set, ReCaptcha is one.
- Limit posts with Orchard Core's Rate Limits (`orchardcore-rate-limits`).

## Templated email editor (`TemplatedEmailLayoutEditor` and `TemplatedEmailTemplateEditor` shapes)

`TemplatedEmailTemplatesEditor` (`CrestApps.OrchardCore.Core.Emails`) edits a module's templated emails: an optional `Layout` (HTML with `{{ Content }}` where each email goes) and, per kind, **Use my template**, **Subject** and **Body**. Since #1376 the single `TemplatedEmailTemplatesEditor` shape is gone: a settings driver renders the `LayoutShapeType` shape (`TemplatedEmailLayoutEditor`, with an optional `Introduction`) in a layout card and one `TemplateShapeType` shape (`TemplatedEmailTemplateEditor`, the entry at `Index`) per kind, each in a card titled after the kind. `Build` fills the model and `Apply` reads it back, checking every part with the restricted Liquid the emails render with. Field names are relative to the driver's prefix.

```csharp
// In the driver: private static readonly LocalizationSource _emailLayoutSource = LocalizationSource.Create<MyEmailSettingsDisplayDriver>("Email layout");
var kinds = _emailOptions.GetKinds(MyConstants.EmailGroup).ToList();

void Fill(TemplatedEmailTemplatesEditorViewModel model, int index)
{
    TemplatedEmailTemplatesEditor.Build(model, kinds, settings.Templates, settings.Layout, _localizerFactory);
    model.Index = index;
}

var results = new List<IDisplayResult>
{
    Initialize<TemplatedEmailTemplatesEditorViewModel>(TemplatedEmailTemplatesEditor.LayoutShapeType, model =>
    {
        Fill(model, 0);
        model.Introduction = S["Write the emails customers get. {{ Content }} is the email as the module builds it."];
    }).Location(l => l.Zone("Content", "5").Card(_emailLayoutSource, "50"))
    .OnGroup(SettingsGroupId),
};

for (var i = 0; i < kinds.Count; i++)
{
    var index = i;

    results.Add(Initialize<TemplatedEmailTemplatesEditorViewModel>(TemplatedEmailTemplatesEditor.TemplateShapeType, model => Fill(model, index))
        .Differentiator(kinds[i].Name)
        .Location(l => l.Zone("Content", "5").Card(kinds[i].Title, (51 + index).ToString(CultureInfo.InvariantCulture)))
        .OnGroup(SettingsGroupId));
}

return Combine(results.ToArray());
```

## List management `minimumSelection`

`list-management-ui` shows bulk actions once `data-minimum-selection` items are checked (default `2`, since row actions cover one item). Set `data-minimum-selection="1"` on the list root when a bulk action has no row action, such as printing one check.

## Confirm buttons in the admin

The confirm dialog is Orchard Core TheAdmin's `window.confirmDialog`, not a CrestApps resource. Admin buttons that only had a confirm message now use it (CrestApps.OrchardCore #1340): render an anchor with `data-url-af="RemoveUrl UnsafeUrl"` and the dialog texts. After confirmation, `UnsafeUrl` POSTs the `href` (query string values become form fields) with the page's antiforgery token, so the target must be an `[HttpPost]` action and the page must contain a form with `__RequestVerificationToken`.

```cshtml
<div class="action-bar-bottom">
    <a class="btn btn-secondary cancel" role="button" asp-action="Index">@T["Cancel"]</a>
    <a class="btn btn-danger action-bar-secondary"
       href="@Url.Action("Void", new { id = Model.Id })"
       data-url-af="RemoveUrl UnsafeUrl"
       data-title="@T["Void the invoice"]"
       data-message="@T["Void this invoice? It can't be undone."]"
       data-ok-text="@T["Void"]"
       data-cancel-text="@T["Keep it"]">@T["Void"]</a>
    <button class="btn btn-primary" type="submit">@T["Save"]</button>
</div>
```

| Attribute | Purpose |
|---|---|
| `data-title`, `data-message` | Dialog heading and text, shown as plain text. Pass names as they are, such as `@T["Delete {0}?", name]`; don't encode them again or use tags |
| `data-ok-text`, `data-cancel-text` | Button labels |
| `data-ok-class`, `data-cancel-class` | Button classes, for example `btn-primary` for a non-destructive action |

`data-url-af="RemoveUrl"` alone confirms and then navigates to the `href` (GET), or, without an `href`, submits the closest form with the element's `name`/`value`. The form goes to its own address, so never put it on a button with its own `formaction` or `asp-action`; use a link with `RemoveUrl UnsafeUrl` instead. Order actions **Cancel** first, secondary actions (`action-bar-secondary`, collapsed into a **More actions** menu on small screens) next, and the main `btn-primary` action last.

Keep every Orchard Core package on one version: the dialog of an older admin theme writes the texts as HTML.

## Text in scripts

Never put `@T["..."]` inside a quoted script string; a translation or a name can end the string. Serialize it, and fill arguments with a function so `$` in a name stays as it is:

```cshtml
<script at="Foot">
    const question = @Json.Serialize(T["Remove {0}?"].Value);
    const show = name => question.replace('{0}', () => name);
</script>
```
