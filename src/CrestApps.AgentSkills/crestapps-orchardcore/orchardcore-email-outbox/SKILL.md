---
name: orchardcore-email-outbox
description: Skill for the CrestApps Orchard Core E-mail Outbox module (CrestApps.OrchardCore.EmailOutbox) and templated e-mails. Covers the dependency-only feature, ITemplatedEmailOutbox.SendAsync that stores an e-mail, tries it at once and retries it with a back-off, TemplatedEmail and TemplatedEmailContent, outbox results and statuses, ITemplatedEmailOutboxObserver, ITemplatedEmailOutboxStore for privacy erasure, the once-only ITemplatedEmailSender, e-mail kinds a site can rewrite in Liquid with AddTemplatedEmailKind and ITemplatedEmailTemplateSource, the background task, retention, and the tenant start failure a second registration of the outbox causes. Use this skill when requests mention sending an e-mail that must not be lost, a durable or transactional e-mail outbox, retrying failed e-mail, confirmation or notice e-mails from code, or rewriting a module's e-mail templates. Strong matches include TemplatedEmailOutboxConstants, AddTemplatedEmailOutboxObserver, AddTemplatedEmails and TemplatedEmailTemplatesEditor.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core E-mail Outbox

## Send E-mail That Must Not Be Lost

You are an Orchard Core expert. Generate accurate code that sends templated e-mail through the CrestApps E-mail Outbox. An e-mail a person waits for (a confirmation link, a requester notice) is stored in the caller's unit of work, tried at once, and tried again when the e-mail service doesn't take it.

### Guidelines

- Depend on the feature `TemplatedEmailOutboxConstants.Feature` (`CrestApps.OrchardCore.EmailOutbox`). It is enabled by dependency only, so it can't be turned on by itself. Mailing Lists, Tickets and Payment Authorizations depend on it.
- Never call `AddTemplatedEmailOutbox()` from your own feature. Only the E-mail Outbox feature registers the outbox: Orchard Core lets a data migration type belong to one feature, so a second registration takes down the tenant that starts after the first.
- Use `ITemplatedEmailOutbox` for e-mail a person waits for, and `ITemplatedEmailSender` (one try, never throws) for e-mail that may be missed.
- The first try happens before your unit of work commits, so send only once the change the e-mail is about is sure to commit.
- Set `Source` to the record the e-mail is about, so an erasure can delete stored e-mails.
- Install third-party module packages in the web/startup project.
- All C# classes must use the `sealed` modifier, except View Models.

### Features

| Feature | ID | Depends on |
|---|---|---|
| E-mail Outbox (dependency only) | `CrestApps.OrchardCore.EmailOutbox` | Nothing. It sends when `OrchardCore.Email` is on; otherwise a send is `Skipped` |

```csharp
[assembly: Feature(
    Id = "Contoso.Inspections",
    Name = "Inspections",
    Category = "Contoso",
    Dependencies =
    [
        "OrchardCore.Email",
        TemplatedEmailOutboxConstants.Feature,
    ]
)]
```

The contracts are in `CrestApps.OrchardCore.Abstractions` (namespace `CrestApps.OrchardCore.Emails`), the registration helpers in `CrestApps.OrchardCore.Core`.

## Sending

```csharp
public sealed class InspectionEmails
{
    private readonly ITemplatedEmailOutbox _outbox;

    internal readonly IStringLocalizer S;

    public InspectionEmails(
        ITemplatedEmailOutbox outbox,
        IStringLocalizer<InspectionEmails> stringLocalizer)
    {
        _outbox = outbox;
        S = stringLocalizer;
    }

    public Task<TemplatedEmailOutboxResult> SendBookedAsync(Inspection inspection, string url, CancellationToken cancellationToken)
        => _outbox.SendAsync(
            new TemplatedEmail
            {
                Kind = "inspection-booked",
                To = inspection.RequesterEmail,
                Culture = inspection.Culture,
                Reference = inspection.Number,
                Source = new RecordRef("Inspection", inspection.ItemId),
                Models = new Dictionary<string, object> { ["Inspection"] = inspection },
            },
            _ => Task.FromResult(new TemplatedEmailContent
            {
                Subject = S["We got your request"],
                Text = S["Your inspection is booked. See it at {0}.", url],
                Html = "<p>" + HtmlEncoder.Default.Encode(S["Your inspection is booked."]) + "</p>",
                Values = new Dictionary<string, string> { ["InspectionUrl"] = url },
            }),
            cancellationToken);
}
```

The build function runs in the e-mail's culture. Return `null` from it to skip the e-mail. The e-mail is rendered once, with the site's template at that time, so later template changes don't reach a queued e-mail.

| Status | Meaning |
|---|---|
| `Sent` | The e-mail service took it |
| `Queued` | The first try failed; the background task tries again |
| `Skipped` | No address, no e-mail service, or the build function returned `null`; nothing is stored |
| `Abandoned` | Given up after six tries |

The retries come 5 minutes, 15 minutes, 1 hour, 4 hours and 12 hours apart. The background task **Send templated e-mails** runs every minute. Sent and abandoned e-mails are deleted after 30 days by the daily data retention task (policy `TemplatedEmailOutbox`). They are stored in the `TemplatedEmails` YesSql collection.

## Observers and Erasure

```csharp
public sealed class InspectionEmailObserver : ITemplatedEmailOutboxObserver
{
    private readonly ILogger _logger;

    public InspectionEmailObserver(ILogger<InspectionEmailObserver> logger)
    {
        _logger = logger;
    }

    public Task DeliveredAsync(TemplatedEmailDelivery delivery, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task RetryingAsync(TemplatedEmailDelivery delivery, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task AbandonedAsync(TemplatedEmailDelivery delivery, CancellationToken cancellationToken = default)
    {
        if (delivery.Kind == "inspection-booked")
        {
            _logger.LogWarning("The notice for {Reference} was not delivered: {Error}", delivery.Reference, delivery.LastError);
        }

        return Task.CompletedTask;
    }
}

public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
        => services.AddTemplatedEmailOutboxObserver<InspectionEmailObserver>();
}
```

Every observer hears every e-mail, so check `Kind` or `Source`. `Properties` set on the `TemplatedEmail` come back on the delivery. For a privacy erasure call `ITemplatedEmailOutboxStore.DeleteBySourceAsync(source)` or `DeleteByRecipientAsync(email)`.

## Let the Site Rewrite an E-mail

```csharp
services
    .AddTemplatedEmailKind(
        "Inspections",
        "inspection-booked",
        LocalizationSource.Create<Startup>("Inspection booked"),
        LocalizationSource.Create<Startup>("{{ InspectionUrl }}: the link to the inspection"))
    .AddTemplatedEmailTemplateSource<InspectionEmailTemplateSource>();
```

`ITemplatedEmailTemplateSource.FindAsync(kind)` returns a `TemplatedEmailOverride` (`Template`, `Layout`, `Values`), or `null` for a kind it doesn't know. A `TemplatedEmailTemplate` has `IsEnabled`, `Subject` and `Body`.

- Templates read `{{ Content }}` (the built HTML), `{{ Subject }}`, `{{ SiteName }}`, each model by its name (`{{ Inspection.Number }}`) and each value by its name. They can't read Orchard's request, user or site objects.
- A template that can't be parsed or rendered falls back to the e-mail the code built.
- For a settings page, reuse the shared editor: `TemplatedEmailTemplatesEditor.Build` and `.Apply` with the `TemplatedEmailTemplatesEditor` shape of CrestApps Resources. **Settings > Mailing lists** and **Settings > Service desk** use it.

To send without the outbox, call `services.AddTemplatedEmails()` and inject `ITemplatedEmailSender`.

## Troubleshooting

- **The tenant fails to start after a second feature is enabled**: a module calls `AddTemplatedEmailOutbox()` itself. Remove the call and depend on `CrestApps.OrchardCore.EmailOutbox`.
- **`ITemplatedEmailOutbox` can't be resolved**: the feature dependency is missing.
- **Always `Skipped`**: enable `OrchardCore.Email`, and check that the person has an address.
- **Always `Queued`**: the e-mail provider refuses the message; read `LastError` in an observer, and test the provider in **Settings > Email**.
- **No admin list of stored e-mails**: the module has no admin pages, permissions, recipe or deployment steps.

See `orchardcore-mailing-lists` and `orchardcore-tickets` for modules that send through it.
