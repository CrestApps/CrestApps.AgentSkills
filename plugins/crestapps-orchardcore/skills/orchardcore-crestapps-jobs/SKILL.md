---
name: orchardcore-crestapps-jobs
description: Skill for the background work of the CrestApps Orchard Core modules, which runs as jobs of Orchard Core's Jobs feature. Covers where to see the runs and change the schedules of CrestApps jobs, limiting their load on the database, several servers and Redis Lock, what stays a background task, the upgrade from background tasks, and writing a job with ExclusiveJob, OneTimeJob, MeasuredTaskRun, LockName and LockTimeout, AddFastJobRecovery and ReplaceBackgroundTask. Use this skill when requests mention CrestApps reminders, renewals, imports, retries or clean-ups that don't run, a CrestApps background task that is gone, too many job runs, a job that must never overlap, a one-time data upgrade, or moving a CrestApps background task to a job. Strong matches include CrestApps.OrchardCore.Jobs, ExclusiveJob, OneTimeJob, OrchardCoreFeatureIds.Jobs, ReplaceBackgroundTask and MaxConcurrentRunsPerServer.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# CrestApps Background Jobs

## Run and Write CrestApps Jobs

You are an Orchard Core expert. Explain, tune and write the background jobs of the CrestApps modules.

### Guidelines

- CrestApps modules do their background work as jobs of the **Jobs** feature (`OrchardCore.Jobs`): each run executes on one server. A feature that has a job depends on **Jobs**, so it is turned on with it. For jobs in general, and for choosing between a job and a background task, see `orchardcore-jobs`.
- Two background tasks are left, because each server has to do them: the clean-up of unfinished content import uploads (files on the disk of the server) and the soft phone health check (counts in its memory).
- Derive a job of yours from `ExclusiveJob`, so its runs never overlap and are measured. Use `OneTimeJob` to upgrade existing data once.
- On several servers, enable a distributed lock such as `OrchardCore.Redis.Lock`. Without one, a run started by hand could execute next to the scheduled one.

## See and Change Them

- **Tools > Jobs > Runs** lists the runs with their status, log and result, such as `reminded: 12`. A job that runs more than once an hour doesn't keep the runs that succeeded.
- **Tools > Jobs > Jobs** lists the jobs. **Run now** starts one; it does nothing while another run of the job holds its lock.
- **Tools > Jobs > Schedules** changes when a job runs, or turns it off.
- A failed run only names the kind of error, such as `TimeoutException`. The details are in the application log.
- Jobs that upgrade data once turn their own schedule off when they are done, so they show as off there.

## Limit the Load

Each run is stored, also one that finds nothing to do: about four small transactions. Jobs that are due in the same minute start together. Give the jobs you don't need every minute a longer schedule, or set these values in the application configuration:

```json
{
  "OrchardCore": {
    "Jobs": {
      "MaxConcurrentRunsPerServer": 10,
      "RunRetentionDays": 7
    }
  }
}
```

- `MaxConcurrentRunsPerServer` (default `0`, no limit) covers all tenants of a server. Keep it above the number of long runs you expect at once. With the Contact Center, leave it at `0` or at 20 or more.
- `RunRetentionDays` (default 30) is how long runs are kept.

## Write a Job

`ExclusiveJob` (namespace `CrestApps.OrchardCore.Jobs`, package `CrestApps.OrchardCore.Abstractions`) takes a lock, does the work in a scope of its own that is committed before the lock is released, and measures the run.

```csharp
using CrestApps.OrchardCore.Diagnostics;
using CrestApps.OrchardCore.Jobs;
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.Jobs;
using OrchardCore.Localization;

public sealed class RenewPassesJob : ExclusiveJob
{
    public const string Name = "RenewPasses";

    // Above the longest expected run.
    public override TimeSpan LockExpiration => TimeSpan.FromMinutes(5);

    public static void Describe(JobDescriptor job)
    {
        job.Title = LocalizationSource.Create<RenewPassesJob>("Pass renewals");
        job.Description = LocalizationSource.Create<RenewPassesJob>("Renews the passes that end today.");
        job.Schedule = "*/15 * * * *";
        job.KeepSucceededRuns = false;
    }

    protected override async Task ExecuteAsync(IServiceProvider serviceProvider, MeasuredTaskRun run, CancellationToken cancellationToken)
    {
        var renewed = await serviceProvider.GetRequiredService<IPassService>().RenewDueAsync(cancellationToken);

        run.AddItems(renewed, "renewed");
    }
}
```

Register it in the startup of the feature, and add `OrchardCoreFeatureIds.Jobs` to the dependencies of the feature in `Manifest.cs`. Without the dependency the job never runs.

```csharp
services.AddJob<RenewPassesJob>(RenewPassesJob.Name, RenewPassesJob.Describe);
```

- The name is permanent and unique among all modules: saved runs and schedules refer to it.
- Resolve services from the `serviceProvider` of `ExecuteAsync`, not from the constructor: the work has a scope of its own.
- Run a job every minute only when someone waits for it. A job that only repeats what failed can run every five minutes, away from the minutes other jobs use (`2-59/5 * * * *`).
- Jobs that change the same records return the same `LockName`, with a `LockTimeout` for how long one waits for another. By default a job only excludes other runs of itself.
- Report a failure you log and swallow with `run.ReportError(exception)`: the run fails once its work is saved. An exception that leaves the job fails the run at once and is logged for you.
- Don't write the text of an exception to the log of the run: it can hold a password or a customer's data.
- There is no request. Build links with `SiteUrlGenerator`, and check for a missing link before you send it.
- Call `services.AddFastJobRecovery()` when a caller waits for the job, so it goes on two minutes after a server stopped instead of five.

### Upgrade Existing Data Once

`OneTimeJob` runs `ExecuteBatchAsync` until it returns `true`, then turns its own schedule off. Keep how far it got in a document.

```csharp
using CrestApps.OrchardCore.Diagnostics;
using CrestApps.OrchardCore.Jobs;
using Microsoft.Extensions.DependencyInjection;

public sealed class PassIndexBackfillJob : OneTimeJob
{
    public const string Name = "PassIndexBackfill";

    public override TimeSpan LockExpiration => TimeSpan.FromMinutes(5);

    protected override string JobName => Name;

    protected override async Task<bool> ExecuteBatchAsync(IServiceProvider serviceProvider, MeasuredTaskRun run, CancellationToken cancellationToken)
    {
        var count = await serviceProvider.GetRequiredService<IPassService>().IndexNextBatchAsync(cancellationToken);

        run.AddItems(count, "indexed");

        // True when nothing is left to do.
        return count == 0;
    }
}
```

### Replace a Background Task

Register the job, remove the task, and carry over the schedule an administrator had changed with `ReplaceBackgroundTask` (package `CrestApps.OrchardCore.YesSql.Core`). The second argument is the full type name the task had:

```csharp
services.AddJob<RenewPassesJob>(RenewPassesJob.Name, RenewPassesJob.Describe);
services.ReplaceBackgroundTask(RenewPassesJob.Name, "Contoso.Passes.BackgroundTasks.RenewPassesBackgroundTask");
```

## Upgrade a Site

- Stop every server before you upgrade a site that runs on several: an older server doesn't know the locks of the jobs.
- Keep the **Background Tasks** feature on until the upgraded site has started. Changed schedules, and tasks that were turned off, are read from it once. A changed lock time isn't kept.
- `XBackgroundTask` classes are now `XJob`, in a `Jobs` namespace. The `task` tag of the `crestapps.background_task.*` metrics has the new class name, so update dashboards and alerts.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| Reminders, renewals or imports don't happen | The schedule of the job under **Tools > Jobs > Schedules**, and its failed runs under **Runs** |
| A CrestApps task is gone from **Tools > Background tasks** | It is a job now: **Tools > Jobs** |
| **Run now** does nothing | Another run holds the lock; the log of the run says so |
| A job stays silent after a server stopped | Its lock has to expire, and the run is reported as failed after five minutes (two with the Contact Center, Telephony or the provider webhook inbox) |
| The database is busy at each full minute | Set `MaxConcurrentRunsPerServer`, or give jobs longer schedules |
| A job of yours never runs | The feature doesn't depend on `OrchardCoreFeatureIds.Jobs` |
