---
name: orchardcore-follow-ups
description: Skill for the CrestApps Orchard Core Follow-ups module (CrestApps.OrchardCore.FollowUps), scheduled follow-up steps about any record, each sent once. Covers AddFollowUpKind with IFollowUpKindHandler and FollowUpStepResult, IFollowUpService (ScheduleAsync, CancelAsync, CancelAllAsync, PauseAsync, ResumeAsync), offsets from an anchor, send windows with Business Hours, IFollowUpNoticeSender, IFollowUpObserver, the FollowUpTimeline view component, Content > Follow-ups, who may see them, FollowUpSettings through the Settings recipe step, retention, and the Follow-up Due Event with the Schedule and Cancel Follow-up tasks. Use this skill when requests mention automatic follow-ups, reminder sequences, drip reminders, chasing an unsigned proposal, or sending something 2, 5 and 10 days after an event. Strong matches include FollowUp, FollowUpKind, FollowUpRequest, FollowUpStepContext, FollowUpSendWindow and ProposalFollowUp.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Orchard Core Follow-ups

## A Sequence of Steps About a Record, Each Sent Once

You are an Orchard Core expert. Generate accurate setup and code for the CrestApps Follow-ups module. A module registers a **kind** of follow-up with a default schedule and a handler that sends one step; the site changes the schedule, the send window and whether the kind is on. Steps run on a leased work queue, so a restart or a second server neither loses nor doubles one.

### Guidelines

- Install `CrestApps.OrchardCore.FollowUps` in the web/startup project. Reference `CrestApps.OrchardCore.FollowUps.Abstractions` from your module.
- The module registers no kind of its own. Proposals registers **Unsigned proposal** (`ProposalFollowUp`). Reminders of calendar events belong to `orchardcore-calendars`, reminders of money owed to `orchardcore-transactions`.
- Register a kind in a startup marked `[RequireFeatures("CrestApps.OrchardCore.FollowUps")]` when follow-ups are optional for your feature.
- Register an `ITimelineAccessProvider` for your record's kind (`AddTimelineAccessProvider<T>()`). Without one nobody sees its follow-ups, not even an administrator, though they are still sent.
- Send last in the handler, after everything that can fail, and give the receiving system the key `{FollowUp.ItemId}:{Step.Number}` where a second message would do harm: a step can be sent twice after a crash.
- The module doesn't know who opted out. Ask `IContactOptOutResolver` in the handler and return `Stop` for people who did.
- Call `CancelAllAsync` where your module deletes a record.
- All recipe JSON must be wrapped in `{ "steps": [...] }`. All C# classes must use the `sealed` modifier, except View Models.

### Feature

| Feature | ID | Depends on |
|---|---|---|
| Follow-ups (category Workflows) | `CrestApps.OrchardCore.FollowUps` | Timeline |

Business Hours, Notifications, Workflows, Deployment and CrestApps Recipes are used when they are on.

## Pages and Permissions

| Page | Route | Permission |
|---|---|---|
| **Content > Follow-ups** | `Admin/follow-ups`, `Admin/follow-ups/{id}` | `ViewFollowUps`, and the right to see the record |
| **Pause**, **Resume**, **Cancel** | `Admin/follow-ups/{id}/pause`, `/resume`, `/cancel` | `ManageFollowUps` |
| **Settings > Follow-ups** (group `followUps`) | one card per kind, and **Ended follow-ups** | `ManageFollowUpSettings` (security critical) |

Administrator gets all three by default.

## Recipe and Deployment

The settings travel with Orchard Core's `Settings` step; the **Follow-up settings** deployment step exports them. Follow-ups themselves are not exported. A kind left out keeps its defaults.

```json
{
  "steps": [
    { "name": "Feature", "enable": [ "CrestApps.OrchardCore.FollowUps" ], "disable": [] },
    {
      "name": "Settings",
      "FollowUpSettings": {
        "RetentionDays": 365,
        "Kinds": {
          "ProposalFollowUp": {
            "Enabled": true,
            "Offsets": [ "2.00:00:00", "5.00:00:00", "10.00:00:00" ],
            "SendWindow": { "From": "09:00:00", "To": "17:00:00", "HoursScheduleId": null }
          }
        }
      }
    }
  ]
}
```

`RetentionDays` is how long ended follow-ups are kept: 365 by default, 3,650 at most, 0 forever. `HoursScheduleId` names a Business Hours schedule, read in its own time zone.

## Register a Kind

```csharp
public sealed class QuoteFollowUpHandler : IFollowUpKindHandler
{
    private readonly IQuoteStore _quotes;
    private readonly IFollowUpNoticeSender _notices;

    public QuoteFollowUpHandler(IQuoteStore quotes, IFollowUpNoticeSender notices)
    {
        _quotes = quotes;
        _notices = notices;
    }

    public async Task<FollowUpStepResult> SendAsync(FollowUpStepContext context, CancellationToken cancellationToken = default)
    {
        var quote = await _quotes.FindByIdAsync(context.FollowUp.Subject.Id, cancellationToken);

        if (quote is null || quote.IsAnswered)
        {
            return FollowUpStepResult.Stop("The quote no longer waits for an answer.");
        }

        var sent = await _notices.SendAsync(new FollowUpNotice
        {
            FollowUp = context.FollowUp,
            Subject = $"Your quote {quote.Number}",
            Text = "Do you have any questions about it?",
        }, cancellationToken);

        return sent ? FollowUpStepResult.Sent() : FollowUpStepResult.Retry("The customer could not be reached.");
    }
}

[RequireFeatures("CrestApps.OrchardCore.FollowUps")]
public sealed class FollowUpsStartup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddFollowUpKind<QuoteFollowUpHandler>("QuoteFollowUp", kind =>
        {
            kind.DisplayName = LocalizationSource.Create<FollowUpsStartup>("Unanswered quote");
            kind.Description = LocalizationSource.Create<FollowUpsStartup>("Asks the customer about a quote they have not answered.");
            kind.DefaultOffsets = [TimeSpan.FromDays(2), TimeSpan.FromDays(5), TimeSpan.FromDays(10)];
        });
    }
}
```

`IQuoteStore` stands for your own store. The name (letters, digits, `_`, `-`, 100 at most) is stored and never changes. `EnabledByDefault` is `true` and `DefaultSendWindow` 9:00 to 17:00 in the site's time zone.

| Result | What happens |
|---|---|
| `Sent(note)` or `null` | Recorded as sent |
| `Skipped(reason)` | Nothing was sent; the next step still comes |
| `Stop(reason)` | This step and the ones after it are canceled |
| `Retry(error)` or an exception | Tried again after 5 minutes, then twice as long each time up to 6 hours; after 10 failed tries it is recorded as failed and the next step follows |

`IFollowUpNoticeSender` notifies a `User` recipient (type `FollowUp.{kind}`) and e-mails any other party (kind `follow-up-{kind}`). It returns `false` when nobody can be reached.

A kind registered without a handler, `AddFollowUpKind(name, configure)`, only starts the **Follow-up Due Event** and the observers. Its steps wait while Workflows is off, unless an observer returns `true` from `SendsStepsOf(kind)`.

## Schedule, Pause and Cancel

```csharp
var subject = new RecordRef("Quote", quote.ItemId);

await followUpService.ScheduleAsync(new FollowUpRequest
{
    Kind = "QuoteFollowUp",
    Subject = subject,
    AnchorUtc = quote.SentUtc,
    Recipient = quote.Customer,
    Data = new Dictionary<string, string> { ["Number"] = quote.Number },
}, cancellationToken);

// Answered:
await followUpService.CancelAsync("QuoteFollowUp", subject, "Answered.", cancellationToken);
```

- The change is saved with your session. `ScheduleAsync` returns `null` when the kind is off or has no steps, and throws `ArgumentException` for an unknown kind. Scheduling the same kind about the same record starts over. `Offsets` replaces the site's schedule for one follow-up.
- Whole days keep the anchor's time of day in the site's time zone. A step due outside the send window waits for its next opening. When several steps are overdue only the latest is sent.
- `ResumeAsync` moves the steps still to come by the time it was paused.
- Set `Recipient` when it is about writing to a person, so personal data requests find it.
- A removed content item, or a record its `IRecordSource` no longer finds, cancels its follow-ups.

`AddFollowUpObserver<T>()` registers an `IFollowUpObserver` (`OnChangedAsync(FollowUpChange)`) told of scheduled, due, skipped, failed, paused, resumed, canceled and completed.

Show a record's follow-ups on its admin page, only while the feature is on:

```cshtml
@await Component.InvokeAsync("FollowUpTimeline", new { subject = "Quote:" + Model.ItemId })
```

## Workflows

| Activity (category Follow-ups) | Notes |
|---|---|
| **Follow-up Due Event** (`FollowUpDueEvent`) | Once per step sent, for one kind or all. Input `FollowUpId`, `Kind`, `Subject`, `SubjectKind`, `SubjectId`, `RecipientKind`, `RecipientId`, `Step`, `StepCount`, `IsLastStep`, `DueUtc`, `AnchorUtc` and the `Data` |
| **Schedule Follow-up Task** (`ScheduleFollowUpTask`) | `FollowUpKind`, `SubjectKind`, `SubjectId`, `RecipientKind`, `RecipientId`, `StartUtc`, `Schedule`; outcomes `Done` (output `FollowUpId`), `Skipped`, `Failed` |
| **Cancel Follow-up Task** (`CancelFollowUpTask`) | Outcomes `Done`, `NotFound`; output `CanceledFollowUps` |

When every workflow that took a step up failed, the step is tried again from the beginning. When at least one worked, it counts as sent.

## Troubleshooting

| Symptom | Check |
|---|---|
| The list is empty | No `ITimelineAccessProvider` for the record's kind, or the user may not see the record. |
| Steps never go out | The kind is off, its send window and business hours never overlap (its card warns), the kind's feature is off, or the **Follow-ups** background task (every minute) is off. |
| "Nothing sends these follow-ups" | The kind has no handler and Workflows is off. |
| Open follow-ups ignore a new schedule | By design: only the send window and whether the kind is on are read when a step is due. |

Related skills: `orchardcore-proposals`, `orchardcore-timeline`, `orchardcore-business-hours`, `orchardcore-notifications`, `orchardcore-workflows`.
