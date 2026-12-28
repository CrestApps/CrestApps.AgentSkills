# Orchard Core Jobs Examples

## Scheduled Job That Never Overlaps

A run started with **Run now** can execute next to the scheduled one. When that would do harm, take a lock.

What a job saves is committed after `ExecuteAsync` returns, which is after the lock is released. Do the work in a child scope, so it is committed while the lock is still held.

```csharp
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.Environment.Shell.Scope;
using OrchardCore.Jobs;
using OrchardCore.Locking.Distributed;

public sealed class PassRenewalJob : IJob
{
    public const string Name = "PassRenewal";

    private readonly IDistributedLock _distributedLock;

    public PassRenewalJob(IDistributedLock distributedLock)
    {
        _distributedLock = distributedLock;
    }

    public async Task ExecuteAsync(JobExecutionContext context, CancellationToken cancellationToken)
    {
        // Set the expiration above the longest expected run.
        var (locker, locked) = await _distributedLock.TryAcquireLockAsync("PassRenewalJob", TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(10));

        if (!locked)
        {
            context.LogWarning("Another run is renewing the passes, so this one did nothing.");

            return;
        }

        await using var acquiredLock = locker;

        var renewed = 0;

        await ShellScope.UsingChildScopeAsync(async scope =>
        {
            var passes = scope.ServiceProvider.GetRequiredService<IPassService>();
            renewed = await passes.RenewDueAsync(cancellationToken);
        });

        context.LogInformation($"{renewed} passes were renewed.");
        context.SetResult(new { Renewed = renewed });
    }
}
```

On several servers, enable a distributed lock such as `OrchardCore.Redis.Lock`. Without one, a lock is only known to its own server.

## Batches as Child Runs

The parent run waits for its child runs, and succeeds when all of them did. Any server executes a batch.

```csharp
using OrchardCore.Jobs;

public sealed class ReindexCatalogJob : IJob
{
    public const string Name = "ReindexCatalog";

    private readonly ICatalogReader _catalogReader;

    public ReindexCatalogJob(ICatalogReader catalogReader)
    {
        _catalogReader = catalogReader;
    }

    public async Task ExecuteAsync(JobExecutionContext context, CancellationToken cancellationToken)
    {
        var productIds = await _catalogReader.GetProductIdsAsync(cancellationToken);

        foreach (var batch in productIds.Chunk(500))
        {
            cancellationToken.ThrowIfCancellationRequested();

            await context.EnqueueChildAsync(ReindexProductsJob.Name, new ReindexProductsParameters { ProductIds = batch });
        }
    }
}

public sealed class ReindexProductsParameters
{
    public string[] ProductIds { get; set; } = [];
}

public sealed class ReindexProductsJob : IJob
{
    public const string Name = "ReindexProducts";

    private readonly ICatalogIndexer _catalogIndexer;

    public ReindexProductsJob(ICatalogIndexer catalogIndexer)
    {
        _catalogIndexer = catalogIndexer;
    }

    public Task ExecuteAsync(JobExecutionContext context, CancellationToken cancellationToken)
        => _catalogIndexer.IndexAsync(context.GetParameters<ReindexProductsParameters>().ProductIds, cancellationToken);
}
```

```csharp
services.AddJob<ReindexCatalogJob>(ReindexCatalogJob.Name, job =>
{
    job.Title = LocalizationSource.Create<ReindexCatalogJob>("Catalog indexing");
    job.AllowManualRun = true;
});

// Only makes sense with the products its parent passes, so it can't be run from the admin.
// Indexing a product twice is harmless, so a failed batch can be tried again.
services.AddJob<ReindexProductsJob>(ReindexProductsJob.Name, job =>
{
    job.Title = LocalizationSource.Create<ReindexProductsJob>("Catalog indexing batch");
    job.MaxAttempts = 3;
});
```

When an attempt of the parent fails, the child runs it queued are canceled, and the next attempt queues its own.

## One Run per Due Record

The background task runs on every server and only reads. The keys make sure that each record is processed by a single run at a time.

```csharp
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.BackgroundTasks;
using OrchardCore.Jobs;
using OrchardCore.Jobs.Models;
using OrchardCore.Localization;
using OrchardCore.Modules;
using YesSql;

[BackgroundTask(
    Schedule = "* * * * *",
    Description = "Queues a run for each reminder that is due.")]
public sealed class DueRemindersBackgroundTask : IBackgroundTask
{
    public static LocalizationSource Title { get; } = LocalizationSource.Create<DueRemindersBackgroundTask>("Due reminders");

    private static readonly TimeSpan _retryAfter = TimeSpan.FromHours(1);

    private readonly IClock _clock;

    public DueRemindersBackgroundTask(IClock clock)
    {
        _clock = clock;
    }

    public async Task DoWorkAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var session = serviceProvider.GetRequiredService<ISession>();
        var jobManager = serviceProvider.GetRequiredService<IJobManager>();

        var due = await session
            .QueryIndex<ReminderIndex>(index => !index.Sent && index.DueUtc < now)
            .ListAsync(cancellationToken);

        foreach (var reminder in due)
        {
            // Without this check, a reminder that fails is queued again every minute.
            var last = await jobManager.FindLastAsync(SendReminderJob.Name, reminder.ReminderId);

            if (last is not null && (!last.IsCompleted || (last.Status == JobRunStatus.Failed && last.CompletedUtc > now - _retryAfter)))
            {
                continue;
            }

            await jobManager.EnqueueAsync<SendReminderJob>(new SendReminderParameters { ReminderId = reminder.ReminderId }, request =>
            {
                request.Trigger = JobTriggers.Schedule;
                request.DeduplicationKey = reminder.ReminderId;
                request.ConcurrencyKey = $"{SendReminderJob.Name}:{reminder.ReminderId}";
                request.CorrelationId = reminder.ReminderId;
            });
        }
    }
}
```

`SendReminderJob` loads the reminder again and returns when it was sent already.

When the date is only set by your own code, skip the background task and queue the run at that date:

```csharp
await _jobManager.EnqueueAsync<SendReminderJob>(new SendReminderParameters { ReminderId = reminder.ReminderId }, request =>
{
    request.DueUtc = reminder.DueUtc;
    request.DeduplicationKey = reminder.ReminderId;

    // A reminder that is moved gets its new date, as long as its run didn't start.
    request.ReplaceQueued = true;
});
```

## Replace the Runs in Progress

Generating a file again makes the run that is generating it useless:

```csharp
await _jobManager.EnqueueAsync<GenerateCatalogJob>(parameters, request =>
{
    request.ConcurrencyKey = $"Catalog:{catalogId}";
    request.CancelInProgress = true;
});
```

The new run starts once the earlier ones ended, so the job has to observe its cancellation token. An earlier run is shown as canceled, and its `Superseded` property is `true`.

## React to the End of a Run

```csharp
using Microsoft.Extensions.Logging;
using OrchardCore.Jobs;
using OrchardCore.Jobs.Models;

public sealed class NewsletterJobRunHandler : IJobRunHandler
{
    private readonly ILogger<NewsletterJobRunHandler> _logger;

    public NewsletterJobRunHandler(ILogger<NewsletterJobRunHandler> logger)
    {
        _logger = logger;
    }

    // Called for the runs of all jobs, once they succeeded, failed on their last attempt, or were canceled.
    public Task CompletedAsync(JobRun run)
    {
        if (run.JobName == SendNewsletterJob.Name && run.Status == JobRunStatus.Failed)
        {
            _logger.LogWarning("The newsletter run '{RunId}' failed.", run.RunId);
        }

        return Task.CompletedTask;
    }
}
```

```csharp
services.AddScoped<IJobRunHandler, NewsletterJobRunHandler>();
```

A handler is called once and isn't retried. When its work can't be missed, make it queue a job.

## Optional Integration

Work in the request when the Jobs feature is off, and in a job when it is on:

```csharp
using OrchardCore.Jobs;

public sealed class CatalogImporter
{
    private readonly IEnumerable<IJobManager> _jobManagers;
    private readonly ICatalogImportService _importService;

    public CatalogImporter(IEnumerable<IJobManager> jobManagers, ICatalogImportService importService)
    {
        _jobManagers = jobManagers;
        _importService = importService;
    }

    public async Task ImportAsync(string importId)
    {
        if (_jobManagers.LastOrDefault() is { } jobManager)
        {
            await jobManager.EnqueueAsync<CatalogImportJob>(new CatalogImportParameters { ImportId = importId }, request =>
            {
                request.DeduplicationKey = importId;
                request.RunAsUser = true;
            });

            return;
        }

        await _importService.ImportAsync(importId);
    }
}
```

```csharp
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.Jobs;
using OrchardCore.Localization;
using OrchardCore.Modules;

[RequireFeatures("OrchardCore.Jobs")]
public sealed class JobsStartup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddJob<CatalogImportJob>(CatalogImportJob.Name, job =>
        {
            job.Title = LocalizationSource.Create<CatalogImportJob>("Catalog import");
        });
    }
}
```

## Test a Job

`JobExecutionContext` is abstract, so a small context is enough to test a job without a server:

```csharp
using Microsoft.Extensions.Logging;
using OrchardCore.Jobs;
using OrchardCore.Jobs.Models;

public sealed class TestJobExecutionContext : JobExecutionContext
{
    public TestJobExecutionContext(JobRun run, IServiceProvider serviceProvider)
    {
        Run = run;
        ServiceProvider = serviceProvider;
    }

    public override JobRun Run { get; }

    public override IServiceProvider ServiceProvider { get; }

    public object Result { get; private set; }

    public List<string> Messages { get; } = [];

    public override void Log(LogLevel level, string message) => Messages.Add(message);

    public override void ReportProgress(int? percent, string message = null)
    {
    }

    public override void SetResult(object result) => Result = result;

    public override Task<JobRun> EnqueueChildAsync(string jobName, object parameters = null, Action<JobRequest> configure = null)
        => Task.FromResult(new JobRun { JobName = jobName });
}
```
