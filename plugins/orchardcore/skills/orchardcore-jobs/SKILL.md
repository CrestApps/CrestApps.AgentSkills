---
name: orchardcore-jobs
description: Skill for the Orchard Core Jobs feature, which runs background work once whatever the number of servers and keeps each run. Covers choosing between a job, a background task, a deferred task and an after-request job, writing an IJob and registering it with AddJob, JobDescriptor settings (Schedule, MaxAttempts, AllowManualRun, KeepSucceededRuns, Permission), queuing runs with IJobManager, delayed runs, deduplication and concurrency keys, child runs, progress, log and result, cancellation, IJobRunHandler, moving a background task to a job, the admin pages, workflow activities, permissions and the OrchardCore Jobs configuration section. Use this skill when requests mention Orchard Core jobs, work that must run once in a web farm, scheduled jobs, job queues, retries, long imports, or job versus background task. Strong matches include OrchardCore.Jobs, IJob, IJobManager, EnqueueAsync, JobExecutionContext, JobRun, JobRequest, IJobRunHandler, IJobScheduleManager, ManageJobs and RunJobTask.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core Jobs - Prompt Templates

## Run Work Once in the Background

You are an Orchard Core expert. Write jobs for work that has to happen once, and background tasks only for work that every server has to do.

### Job or Background Task?

Ask one question first: **if the site runs on three servers, should this work happen once or three times?**

- **Once** → write a **job** (`IJob`). A single server executes each run, and the run is stored with its status, log and result.
- **On each server** → write a **background task** (`IBackgroundTask`). Every server runs it on its own copy of the schedule.

Most scheduled work is a job. One server today is no reason to pick a background task: the site can get a second one later.

| The work | Use | Why |
| --- | --- | --- |
| Send reminders, newsletters or a nightly report | Job with a `Schedule` | Three servers would send it three times |
| Charge cards, renew subscriptions, close periods | Job with a `Schedule` and a lock | Must never happen twice |
| Trim or change records in the database | Job with a `Schedule` | The database is shared |
| Call another system: sync, import, export, webhook retry | Job | One call is enough, and the run shows what failed |
| Long work a user starts: import, bulk update, file generation | Job queued with `IJobManager` | Progress, cancellation, and a page to follow it |
| Do something at a given date | Job queued with `DueUtc` | The run is stored, so a restart doesn't lose it |
| Large work to share between servers | Job that queues child runs | Any server takes a batch |
| Clean the temporary files of the server | Background task | Each server has its own disk |
| Refresh or flush something in memory, report per-server health | Background task | Each server has its own memory |
| Update an index stored on the disk of each server, as Lucene does | Background task | Each server has its own copy |
| Look every minute for records that are due | Background task that only reads and queues a job run per record, or a job with a schedule | See [Finding What Is Due](#finding-what-is-due) |
| React to data that was just saved | `ShellScope.AddDeferredTask` | Short, part of the request; see `orchardcore-deferred-tasks` |
| Short work after the response that may be lost on a restart | `HttpBackgroundJob.ExecuteAfterEndOfRequestAsync` | Not stored, not retried; see `orchardcore-deferred-tasks` |

How they differ:

| | Background task | Job |
| --- | --- | --- |
| Runs | On every server | On the one server that takes the run first |
| Started by | Its schedule, or by hand on one server | Code, a schedule, the admin, a workflow, another run |
| State | In memory, per server, lost on restart | In the database, the same from every server |
| Parameters, progress, log, result | No | Yes |
| Retries | No, only the next occurrence | `MaxAttempts` with a growing delay |
| Cancellation | No | From the admin or from code, on any server |
| Needs a distributed lock | Yes, to avoid overlap, and it still runs once per server | No, to run each queued run once |
| Constructor | Singleton; resolve scoped services in `DoWorkAsync` | Created for each run in its scope; inject any service |
| Admin | **Tools** → **Background tasks** | **Tools** → **Jobs** |

Don't make a background task "run once" with `LockTimeout` and `LockExpiration`. The lock only prevents two servers from running it at the same time: each server still runs it, one after the other.

Don't pick a job for work that is only about one server. If a run needs a file that only the current server has, set `RequireCurrentNode`; if all servers need the work, it is a background task.

### Guidelines

- Reference `OrchardCore.Jobs.Abstractions` and add `OrchardCore.Jobs` to the `Dependencies` of the feature. Without the Jobs feature, `IJobManager` isn't registered and no job runs.
- For an optional integration, register the job in a startup with `[RequireFeatures("OrchardCore.Jobs")]`, and inject `IEnumerable<IJobManager>` where the code must also work without it.
- Give the job a constant `Name` and never change it: stored runs and schedules refer to it. Names are unique across modules and ignore case. Registering a name again replaces the job of another module.
- `Title` and `Description` are `LocalizationSource` values in sentence case.
- Don't register the job in the service container, and keep no state in its fields. Store what the next run needs.
- A job makes **one attempt** by default. Set `MaxAttempts` higher only when it can run again from the start, because an attempt that fails or whose server stops is followed by another one.
- Pass identifiers as parameters, not entities. The parameters class needs a parameterless constructor. Parameters are stored and can be read in the admin by people who manage jobs, so never put a secret in them, in the log or in the result.
- Observe the cancellation token. A run can only be canceled, or stop with its server, when the job checks it.
- Set `KeepSucceededRuns = false` on a job that runs more than about once an hour. Failed runs are always kept.
- Each run is stored, also one that finds nothing to do. Run a job every minute only when someone waits for its work.
- Always seal classes.

### Write a Job

```csharp
using OrchardCore.Jobs;

public sealed class SendNewsletterParameters
{
    public string NewsletterId { get; set; }
}

public sealed class SendNewsletterJob : IJob
{
    public const string Name = "SendNewsletter";

    private readonly INewsletterService _newsletterService;

    public SendNewsletterJob(INewsletterService newsletterService)
    {
        _newsletterService = newsletterService;
    }

    public async Task ExecuteAsync(JobExecutionContext context, CancellationToken cancellationToken)
    {
        var parameters = context.GetParameters<SendNewsletterParameters>();
        var recipients = await _newsletterService.GetRecipientsAsync(parameters.NewsletterId);

        for (var i = 0; i < recipients.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await _newsletterService.SendAsync(parameters.NewsletterId, recipients[i]);
            context.ReportProgress((i + 1) * 100 / recipients.Count, $"{i + 1} of {recipients.Count} emails sent.");
        }

        context.LogInformation($"{recipients.Count} emails were sent.");
        context.SetResult(new { Sent = recipients.Count });
    }
}
```

- What the job saves in its scope, such as with the YesSql session, is committed when it returns, before the run is recorded as succeeded. A commit that fails fails the run.
- An exception fails the attempt. Its message and stack trace are stored on the run.
- `context.Run`, `context.Attempt` and `context.ServiceProvider` are available too. The log of a run keeps at most 200 entries; use `ILogger` for details.
- There is no request. Links use the base URL of the site settings.

### Register It

```csharp
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.Localization;
using OrchardCore.Modules;

public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddJob<SendNewsletterJob>(SendNewsletterJob.Name, job =>
        {
            job.Title = LocalizationSource.Create<SendNewsletterJob>("Newsletter");
            job.Description = LocalizationSource.Create<SendNewsletterJob>("Sends a newsletter to its recipients.");
        });
    }
}
```

```csharp
using OrchardCore.Modules.Manifest;

[assembly: Feature(
    Id = "MyModule.Newsletters",
    Name = "Newsletters",
    Description = "Sends newsletters.",
    Category = "Messaging",
    Dependencies = ["OrchardCore.Jobs"]
)]
```

| `JobDescriptor` | Default | Description |
| --- | --- | --- |
| `Title`, `Description` | | Shown in the admin. The name is shown when `Title` isn't set. |
| `Schedule` | `null` | Cron expression with five fields. The schedule is created with it, then belongs to the site: an administrator can change or disable it. Changing the value in code later doesn't change a schedule that exists. |
| `ScheduleEnabled` | `true` | Whether that schedule is created enabled. |
| `MaxAttempts` | `1` | Attempts a run may make. |
| `RetryDelay` | 30 seconds | Wait before the second attempt. It doubles for each following one. |
| `AllowManualRun` | `false` | Allows running and scheduling it from the admin, and running it from a workflow. A job with a `Schedule` always allows it. Leave it off when runs only make sense with the parameters your code passes. |
| `Permission` | `null` | Needed in addition to **Manage jobs** to run it, manage its schedules and runs, and read parameters, result and log. Set it when the job does something that has its own permission. |
| `KeepSucceededRuns` | `true` | Turn it off for a job that runs often. |

### Queue a Run

```csharp
using OrchardCore.Jobs;
using OrchardCore.Jobs.Models;

public sealed class NewsletterScheduler
{
    private readonly IJobManager _jobManager;

    public NewsletterScheduler(IJobManager jobManager)
    {
        _jobManager = jobManager;
    }

    public Task<JobRun> ScheduleAsync(string newsletterId, string title, DateTime? sendUtc)
        => _jobManager.EnqueueAsync<SendNewsletterJob>(
            new SendNewsletterParameters { NewsletterId = newsletterId },
            request =>
            {
                request.Title = title;
                request.DueUtc = sendUtc;
                request.DeduplicationKey = newsletterId;
            });
}
```

The run is saved with the current YesSql session, so it is only queued when the request completes. The server that queued it starts it when the request ends; other servers look for due runs every minute.

| `JobRequest` | Use it to |
| --- | --- |
| `Title` | Tell what the run is about in the list. |
| `DueUtc` | Start it at a later date. |
| `DeduplicationKey` | Not queue the same work twice. While a run of the job with this key hasn't ended, that run is returned. |
| `ReplaceQueued` | Give a run with the same `DeduplicationKey` that hasn't started the new parameters, title and date, for example to reschedule it. |
| `ConcurrencyKey` | Execute the runs with this key one at a time, on any server. |
| `CancelInProgress` | Replace earlier runs with the same `ConcurrencyKey`: queued ones are canceled, running ones are asked to stop. Requires a `ConcurrencyKey`. |
| `CorrelationId` | Link the run to a record, such as a content item. |
| `MaxAttempts` | Override the attempts of the job for this run. |
| `RunAsUser` | Execute it as the user of the current request. Child runs inherit it, an `IJobRunHandler` doesn't. |
| `RequireCurrentNode` | Only execute it on this server, for a file that only this server has. The run fails if the server stops first. |

`IJobManager` also has `GetAsync`, `FindActiveAsync`, `FindLastAsync`, `ListChildrenAsync`, `CancelAsync`, `RerunAsync` and `DeleteAsync`. Show a user the result with a link to the `Details` action of the `JobRun` controller in the `OrchardCore.Jobs` area; the user a run executes as can open it without the job permissions.

### Schedule a Job

```csharp
services.AddJob<PassRenewalJob>(PassRenewalJob.Name, job =>
{
    job.Title = LocalizationSource.Create<PassRenewalJob>("Pass renewals");
    job.Description = LocalizationSource.Create<PassRenewalJob>("Renews the passes that end today.");
    job.Schedule = "0 3 * * *";
});
```

- An occurrence queues one run whatever the number of servers. While the run of an occurrence hasn't ended, the next occurrences don't queue another one. Occurrences missed while no server ran result in one run.
- **Run now and a schedule can overlap.** A run started by hand doesn't share the deduplication key of the schedule, and neither has a concurrency key. When two runs at the same time would do harm, such as charging a card twice, take a lock in the job with `IDistributedLock`, and enable a distributed lock such as `OrchardCore.Redis.Lock` on several servers. See [references/jobs-examples.md](references/jobs-examples.md).
- A schedule follows the time zone of the site unless one is selected in the admin.
- `IJobScheduleManager` lists, saves and deletes schedules from code. A declared schedule can be changed and disabled, not deleted.

### Finding What Is Due

When records have a date of their own, choose one of these:

- **Queue the run when the date is known**, with `DueUtc`, the identifier as `DeduplicationKey` and `ReplaceQueued = true`. Use it when all changes to the date go through your code.
- **A scheduled job that processes all due records** in one run. Use it when they are quick to process together.
- **A background task that only reads, and queues one run per record** with the identifier as `DeduplicationKey` and in the `ConcurrencyKey`. Every server looks, and a single run executes. Publish Later and Archive Later work this way. Use it when each record deserves its own run, log and retry.

### Permissions

| Permission | Allows |
| --- | --- |
| `ViewJobs` | See the jobs, their runs and schedules, without the parameters, result, log and exception details. |
| `ManageJobs` | Run, cancel, rerun and delete, change schedules, and read those details. |

Administrators have both. A job with a `Permission` needs that one too.

### Admin Pages

- **Tools** → **Jobs** → **Runs** lists the runs, filtered by status and job. A run shows its timeline, attempts, server, progress, log, result, error and child runs, and can be canceled, run again or deleted.
- **Tools** → **Jobs** → **Jobs** lists the jobs, with **Run now**, **Run with parameters** and **Add schedule**.
- **Tools** → **Jobs** → **Schedules** changes, enables and disables the schedules.

The pages read the database, so they show the same from every server and need no session affinity.

| Status | Meaning |
| --- | --- |
| `Queued` | Waits for a server, or for its date (shown as **Scheduled**). |
| `Running` | A server executes it. |
| `Waiting` | The job is done, its child runs are not. |
| `Succeeded` | It completed, and so did its child runs. |
| `Failed` | Its last attempt failed, its server stopped, or a child run didn't succeed. |
| `Canceled` | It was canceled, or replaced by a more recent run (`Superseded`). |

### Configuration

```json
{
  "OrchardCore": {
    "Jobs": {
      "MaxConcurrentRuns": 4,
      "MaxConcurrentRunsPerServer": 0,
      "HeartbeatSeconds": 10,
      "AbandonedAfterMinutes": 5,
      "RunRetentionDays": 30
    },
    "Node": {
      "Id": "web-1"
    }
  }
}
```

- `MaxConcurrentRuns` is per job, tenant and server. `MaxConcurrentRunsPerServer` covers all tenants of a server; `0` is no limit. Set it in the application configuration, because the value of the first tenant applies.
- A run that hasn't reported for `AbandonedAfterMinutes` is queued again when it has attempts left, and fails otherwise.
- `Node:Id` replaces the machine name and process identifier as the name of the server. It must be unique among the running instances, so never put one value in a file that all servers share.
- Without the `ShellWarmup` option of the background service, a server only executes runs of a tenant after that tenant served a request on it.

### Enable the Feature

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "OrchardCore.Jobs"
      ],
      "disable": []
    }
  ]
}
```

There is no recipe or deployment step for schedules. Declare the schedule in code, or save it with `IJobScheduleManager` from a migration or a custom step.

### Workflows

- **Run Job Task** (`RunJobTask`) queues a job that allows manual runs, with a title and JSON parameters written in Liquid. With **Wait for the run to end** on (the default), the workflow continues with **Succeeded** or **Failed**, otherwise with **Queued** or **Failed**. The run ID or the run is its last result.
- **Job Run Completed Event** (`JobRunCompletedEvent`) starts or resumes a workflow when a run ends, for one job or all, and for succeeded or failed runs.
- The **Run workflow** job (`RunWorkflow`) starts a workflow from its `WorkflowTypeId`, with optional `Inputs` and `CorrelationId`. Schedule it to run a workflow on a single server.

See `orchardcore-workflows`.

### Move a Background Task to a Job

1. Check that the work has to happen once. If each server needs it, keep the task.
2. Move the code of `DoWorkAsync` to `IJob.ExecuteAsync`, and inject the scoped services in the constructor.
3. Replace `services.AddSingleton<IBackgroundTask, X>()` with `services.AddJob<X>(X.Name, ...)`, move `Schedule` to the descriptor, and set `ScheduleEnabled = false` when the task had `Enable = false`.
4. Remove `LockTimeout` and `LockExpiration`. Take a lock in the job only if a manual run must not overlap the scheduled one.
5. Move state kept in fields to the database: the next run can be on another server.
6. Add `OrchardCore.Jobs` to the dependencies of the feature.
7. Tell the site owners that a schedule changed under **Tools** → **Background tasks** isn't carried over, and has to be set under **Tools** → **Jobs** → **Schedules**.

### Troubleshooting

| Symptom | Check |
| --- | --- |
| `Unable to resolve service for type 'IJobManager'` | The feature doesn't depend on `OrchardCore.Jobs`. |
| `The type ... is not registered as a job` | `AddJob` is missing, or in the startup of a feature that is off. |
| A run is never queued | The request failed or its session was canceled: runs are saved with it. |
| A run stays queued | A run with the same `ConcurrencyKey` executes, `MaxConcurrentRuns` is reached, or its feature is off. A run whose job isn't available fails after a day. |
| A run failed with "The server that was executing the run stopped." | The application restarted. Raise `MaxAttempts` if the job can start again from the beginning. |
| **Run now** isn't offered | Set `AllowManualRun`, or declare a `Schedule`. |
| Cancel has no effect | The job doesn't observe its cancellation token. |
| A new `Schedule` in code has no effect | The schedule exists already. Change it in the admin or with `IJobScheduleManager`. |
| The list is full of runs that did nothing | Set `KeepSucceededRuns = false`, or run the job less often. |

See [references/jobs-examples.md](references/jobs-examples.md) for a job with a lock, child runs, one run per due record, replacing runs in progress, a run handler, and a test.
