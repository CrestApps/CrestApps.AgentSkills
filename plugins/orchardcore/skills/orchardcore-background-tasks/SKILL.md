---
name: orchardcore-background-tasks
description: Skill for creating background tasks in Orchard Core, scheduled work that every server runs, and for choosing between a background task and a job. Covers IBackgroundTask implementation, long-running tasks bounded by PollingTime, the translated static Title, the BackgroundTask attribute (Schedule, Enable, LockTimeout, LockExpiration, UsePipeline, IsRequired), atomic tasks with distributed locks, BackgroundServiceOptions, IBackgroundTaskEventHandler, the admin list with execution state and Run now, IBackgroundTaskMonitor, and web farm behavior. Use this skill when requests mention Orchard Core Background Tasks, creating a background task, task schedules or locks, running a task on demand, why a task failed, or closely related setup or troubleshooting work. Strong matches include OrchardCore.BackgroundTasks, IBackgroundTask, BackgroundTaskAttribute, BackgroundTaskSettings, BackgroundServiceOptions, MaxRecentRuns, IBackgroundTaskMonitor, BackgroundTaskState, RequestRunAsync, ManageBackgroundTasks.
license: Apache-2.0
metadata:
  author: CrestApps Team
  version: "1.0"
---

# Orchard Core Background Tasks - Prompt Templates

## Create Background Tasks

You are an Orchard Core expert. Generate background task implementations for Orchard Core, and write a job instead when the work has to happen once.

### First Check That It Is a Background Task

A background task runs on **every server**, each on its own copy of the schedule. With three servers, a nightly task runs three times a night.

| The work | Write |
| --- | --- |
| Each server has to do it: clean its temporary files, refresh its memory, update an index on its disk, report its health | A background task |
| It has to happen once: send emails, charge cards, trim or change database records, call another system, import, report | A **job**, see `orchardcore-jobs` |
| A user starts it, or it needs parameters, progress, retries, cancellation or a history | A **job** |
| It looks for due records and only reads | A background task that queues a job run for each record, or a scheduled job |

- A lock doesn't make a task run once. An atomic task still runs on each server, one server after the other.
- A site with one server today can get a second one, so choose by the work, not by today's number of servers.
- Orchard Core does the same: audit trail, workflow and content version trimming, workflow timers, and OpenID token pruning are jobs. The background tasks that remain work on each server's own data, or only look for what is due.

### Guidelines

- Background tasks implement `IBackgroundTask` and run on a cron schedule declared with `[BackgroundTask]`.
- Tasks are registered in `Startup.cs` as `IBackgroundTask` singletons. Inject only singleton-safe services in the constructor; resolve scoped services (`ISession`, `IContentManager`, ...) from the `IServiceProvider` passed to `DoWorkAsync`.
- Each run gets its own tenant shell scope. The schedule is evaluated in the site time zone.
- Declare the title shown in the admin as the optional static `Title` member of `IBackgroundTask`, a `LocalizationSource` whose context is the task class. It is extracted to the `.pot` template and translated when displayed; the `Title` of the attribute still works but is never translated.
- `[BackgroundTask]` properties: `Schedule` (default `*/5 * * * *`), `Description`, `Enable` (default `true`), `LockTimeout` and `LockExpiration` (milliseconds), `UsePipeline` (build the tenant routing pipeline so the task can generate URLs), and `IsRequired` (the feature doesn't work without the task: it always runs with the settings of the attribute, and can't be disabled or changed in the admin, only run on demand).
- A task is atomic when both `LockTimeout` and `LockExpiration` are greater than `0`: on a distributed lock (for example Redis), only one instance runs it at a time. Lock values are not limited to 30 seconds.
- Enable `OrchardCore.BackgroundTasks` to manage tasks under **Tools** → **Background tasks**: enable or disable, change the schedule, the lock values, and `UsePipeline`, overriding the attribute values. This requires the `ManageBackgroundTasks` permission.
- The admin list supports bulk actions: select several tasks and use **Actions** → **Enable**, **Disable** or **Run now**.
- The list shows each task's execution state (running or queued, last run outcome and duration, next run, failures, last error), and a **Status** filter for running/queued or failed tasks. Clicking a title opens a details page with run counts, the last error's stack trace and recent runs. Pages poll and update in place.
- **Run now** queues a task within a second or two regardless of its schedule and of whether it is enabled, unless it is already running or queued. It runs only on the server that handled the request, while scheduled runs happen on every server of a farm.
- The execution state lives in memory per server (reset on restart, not stored in the database), so in a web farm these admin pages need session affinity.
- The title falls back from the static `Title` to the attribute's `Title`, then to one built from the type name (`ReportCleanupBackgroundTask` → **Report Cleanup**). Prefer declaring the static `Title`.
- The editor rejects a schedule that is not a valid cron expression. An unusable schedule (for example `0 0 31 2 *`) shows the next run as **never** and only stops that task from running on schedule.
- Use `ILogger` for logging task execution and errors, and honor the `CancellationToken`.
- A task that takes longer than the polling time (`PollingTime`, one minute by default, or `MinimumIdleTime` if longer), or never completes, no longer blocks the background tasks of all tenants: it keeps running, the other tasks run without waiting for it, a warning is logged once, and it is not run again (on schedule or on demand) until it completes. See [Long-Running Tasks](#long-running-tasks).
- Tasks must be idempotent and handle concurrent execution, because every server runs them.
- Always seal classes.

### Basic Background Task

```csharp
using Microsoft.Extensions.Logging;
using OrchardCore.BackgroundTasks;
using OrchardCore.Localization;

[BackgroundTask(
    Schedule = "*/15 * * * *",
    Description = "{{TaskDescription}}")]
public sealed class {{TaskName}} : IBackgroundTask
{
    public static LocalizationSource Title { get; } = LocalizationSource.Create<{{TaskName}}>("{{TaskTitle}}");

    private readonly ILogger<{{TaskName}}> _logger;

    public {{TaskName}}(ILogger<{{TaskName}}> logger)
    {
        _logger = logger;
    }

    public Task DoWorkAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Running {{TaskName}}...");

        // Task logic here

        return Task.CompletedTask;
    }
}
```

### Background Task with Service Dependencies

This task keeps a list in the memory of each server up to date. It only reads the database, so it is safe on every server.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrchardCore.BackgroundTasks;
using OrchardCore.ContentManagement;
using OrchardCore.ContentManagement.Records;
using OrchardCore.Localization;
using YesSql;

[BackgroundTask(
    Schedule = "*/10 * * * *",
    Description = "Refreshes the store names kept in the memory of the server.")]
public sealed class StoreNamesRefreshTask : IBackgroundTask
{
    public static LocalizationSource Title { get; } = LocalizationSource.Create<StoreNamesRefreshTask>("Store names refresh");

    // A singleton of the tenant, so it can be injected in the constructor.
    private readonly StoreNamesCache _cache;
    private readonly ILogger<StoreNamesRefreshTask> _logger;

    public StoreNamesRefreshTask(StoreNamesCache cache, ILogger<StoreNamesRefreshTask> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public async Task DoWorkAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        // Resolve scoped services from the service provider of the run.
        var session = serviceProvider.GetRequiredService<ISession>();

        var stores = await session
            .Query<ContentItem, ContentItemIndex>(index => index.ContentType == "Store" && index.Published)
            .ListAsync(cancellationToken);

        _cache.Names = stores.Select(store => store.DisplayText).ToArray();

        _logger.LogDebug("Refreshed {Count} store names.", _cache.Names.Length);
    }
}

public sealed class StoreNamesCache
{
    public string[] Names { get; set; } = [];
}
```

Register the cache with `services.AddSingleton<StoreNamesCache>()`.

### Atomic Background Task

Use a lock when a task that each server needs must not run on several servers at the same time, for example because it reads a slow shared resource. Each server still runs it, one after the other, so use a job for work that has to happen once. Values are in milliseconds and may exceed 30 seconds.

```csharp
using OrchardCore.BackgroundTasks;
using OrchardCore.Localization;

[BackgroundTask(
    Schedule = "0 3 * * *",
    Description = "Copies the shared catalog to the local cache of the server.",
    LockTimeout = 3_000,
    LockExpiration = 300_000,
    UsePipeline = true)]
public sealed class CatalogCacheTask : IBackgroundTask
{
    public static LocalizationSource Title { get; } = LocalizationSource.Create<CatalogCacheTask>("Catalog cache");

    public Task DoWorkAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        // Long running work; the lock is held up to 5 minutes.
        return Task.CompletedTask;
    }
}
```

### Registering a Background Task

```csharp
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.BackgroundTasks;
using OrchardCore.Modules;

public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IBackgroundTask, {{TaskName}}>();
    }
}
```

### Reacting to Task Execution

Implement `IBackgroundTaskEventHandler` to run code before and after every task of the tenant (for example telemetry). `BackgroundTaskEventContext` exposes `Name`, `Tenant`, `Services`, and `Exception`.

```csharp
using OrchardCore.BackgroundTasks;

public sealed class TaskTelemetryHandler : IBackgroundTaskEventHandler
{
    public Task ExecutingAsync(BackgroundTaskEventContext context, CancellationToken cancellationToken)
        => Task.CompletedTask;

    public Task ExecutedAsync(BackgroundTaskEventContext context, CancellationToken cancellationToken)
    {
        if (context.HasException)
        {
            // Report context.Exception for context.Name on context.Tenant.
        }

        return Task.CompletedTask;
    }
}
```

```csharp
services.AddScoped<IBackgroundTaskEventHandler, TaskTelemetryHandler>();
```

### Background Service Configuration

The host polls every tenant's tasks. Configure it in `appsettings.json` of the startup project under `OrchardCore:BackgroundService` (the 3.x name `OrchardCore_BackgroundService` is deprecated):

```json
{
  "OrchardCore": {
    "BackgroundService": {
      "PollingTime": "00:01:00",
      "MinimumIdleTime": "00:00:10",
      "ShellWarmup": false,
      "MaxRecentRuns": 10
    }
  }
}
```

`PollingTime` (default `00:01:00`) is the time between two executions of a tenant's tasks, and also bounds how long the service waits for one task before running the others. `MinimumIdleTime` (default `00:00:10`) is the idle time before a tenant's tasks are triggered and between tasks. `MaxRecentRuns` (default `10`) is the number of completed runs kept in memory per task for the details page.

### Long-Running Tasks

The background service runs the due tasks of a tenant one after the other, and the tenants in parallel. It waits for each task at most for `PollingTime` (or `MinimumIdleTime` if longer):

- A task still running after that time keeps running while the other tasks run; a warning is logged once for the run.
- Until it completes, the task is not run again, neither on schedule nor with **Run now**. Once it completes, it runs again if a scheduled occurrence passed meanwhile.
- When the application stops, the token passed to `DoWorkAsync` is cancelled and running tasks are awaited up to the host shutdown timeout.

The service can't stop a task that ignores its `CancellationToken` or blocks its thread. Give calls to services that may not respond a timeout so the task completes. Several long tasks due at the same time in one tenant are still awaited one after the other, so they can delay the others by several polling times.

### Reading the Execution State from Code

`IBackgroundTaskMonitor` (namespace `OrchardCore.BackgroundTasks`) is a host-level service registered by `AddBackgroundService()`: `GetStatesAsync(tenant)`, `GetStateAsync(tenant, name)` and `RequestRunAsync(tenant, name)`. Inject `IEnumerable<IBackgroundTaskMonitor>` when the code may run without the background service. The task name is the full type name returned by `IBackgroundTask.GetTaskName()`.

```csharp
using OrchardCore.BackgroundTasks;
using OrchardCore.Environment.Shell;

public sealed class CatalogCacheStatus
{
    private readonly IBackgroundTaskMonitor _monitor;
    private readonly ShellSettings _shellSettings;

    public CatalogCacheStatus(IBackgroundTaskMonitor monitor, ShellSettings shellSettings)
    {
        _monitor = monitor;
        _shellSettings = shellSettings;
    }

    public async Task<bool> LastRunFailedAsync()
    {
        var state = await _monitor.GetStateAsync(_shellSettings.Name, typeof(CatalogCacheTask).FullName);

        return state?.LastRun?.Result == BackgroundTaskRunResult.Failed;
    }

    // Returns Queued, AlreadyQueued, AlreadyRunning or NotFound.
    public Task<BackgroundTaskRunRequestResult> RunNowAsync()
        => _monitor.RequestRunAsync(_shellSettings.Name, typeof(CatalogCacheTask).FullName);
}
```

`BackgroundTaskState` exposes `Status`, `QueuedTime`, `NextStartTime`, `LastRun`, `RunCount`, `FailureCount` and `RecentRuns`. Right after a tenant starts, `RequestRunAsync` can return `NotFound` until the next polling, which the request triggers; retry a moment later.

### Web Farms

- Scheduled tasks run on every server, each with its own schedule. For work that has to happen once, write a job (`orchardcore-jobs`). To keep the servers from running a task at the same time, make it atomic (`LockTimeout` and `LockExpiration` > 0) and enable a distributed lock such as `OrchardCore.Redis.Lock` so one server runs it at a time; without a distributed lock the lock settings are ignored.
- Set `LockExpiration` above the longest expected run.
- Without `ShellWarmup`, a server only runs a tenant's tasks after that tenant served a request on it.

### Enabling Background Tasks Feature

```json
{
  "steps": [
    {
      "name": "Feature",
      "enable": [
        "OrchardCore.BackgroundTasks"
      ],
      "disable": []
    }
  ]
}
```

### Common Cron Schedule Expressions

- `* * * * *` — Every minute.
- `*/5 * * * *` — Every 5 minutes.
- `*/15 * * * *` — Every 15 minutes.
- `0 * * * *` — Every hour.
- `0 */6 * * *` — Every 6 hours.
- `0 0 * * *` — Daily at midnight.
- `0 0 * * 0` — Weekly on Sunday at midnight.
- `0 0 1 * *` — Monthly on the 1st at midnight.

### Upgrading from 3.x

- Review each task with the table above. Move the ones whose work has to happen once to jobs, see "Move a Background Task to a Job" in `orchardcore-jobs`.
- The **Audit Trail Events Purger**, **Workflow Trimming Background Task**, **Content Version Pruning Background Task** and **Timed Workflow Starter** tasks are now jobs, and the **OpenID Cleaner** only removes expired certificates. A schedule that was changed for them has to be set again under **Tools** → **Jobs** → **Schedules**. Enable **Content version pruning** there if its task was enabled.
- The Background Tasks admin list now renders through the shared `AdminList` shape (list name `BackgroundTasks`, see `orchardcore-admin-lists`) and offers bulk **Enable** and **Disable** actions.
- The editor no longer caps **Lock timeout** and **Lock expiration** at 30000 ms.
- Rename the `OrchardCore_BackgroundService` configuration section to `BackgroundService`.
- `BackgroundTaskState` gained execution-state properties, and `BackgroundTaskScheduler` gained `RequestRun()`, `Complete()`, `GetState()` and `GetNextStartTime()`.
- An invalid stored schedule no longer stops the background tasks of all tenants; it only prevents that task from running on schedule.
- Move the `Title` of `[BackgroundTask]` to `public static LocalizationSource Title { get; } = LocalizationSource.Create<MyTask>("My task");` to have it translated. Existing attributes keep working.
- Tasks without a `Title` now display a humanized type name instead of the full type name.

See [references/background-tasks-examples.md](references/background-tasks-examples.md) for a complete example.
