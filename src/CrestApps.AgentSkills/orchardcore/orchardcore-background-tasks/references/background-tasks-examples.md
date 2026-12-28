# Orchard Core Background Tasks Examples

## Example 1: Clean Up the Temporary Files of the Server

Each server has its own temporary folder, so each server has to clean it. That makes it a background task:

```csharp
using Microsoft.Extensions.Logging;
using OrchardCore.BackgroundTasks;
using OrchardCore.Environment.Shell;
using OrchardCore.Localization;

[BackgroundTask(
    Schedule = "0 * * * *",
    Description = "Deletes the temporary export files of this server after a day.")]
public sealed class ExportFilesCleanupTask : IBackgroundTask
{
    public static LocalizationSource Title { get; } = LocalizationSource.Create<ExportFilesCleanupTask>("Export files cleanup");

    private readonly ShellSettings _shellSettings;
    private readonly ILogger<ExportFilesCleanupTask> _logger;

    public ExportFilesCleanupTask(ShellSettings shellSettings, ILogger<ExportFilesCleanupTask> logger)
    {
        _shellSettings = shellSettings;
        _logger = logger;
    }

    public Task DoWorkAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        // The folder is per tenant, so a tenant never deletes the files of another one.
        var folder = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "contoso-exports", _shellSettings.Name));

        if (!folder.Exists)
        {
            return Task.CompletedTask;
        }

        var limit = DateTime.UtcNow.AddDays(-1);

        foreach (var file in folder.EnumerateFiles())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (file.LastWriteTimeUtc >= limit)
            {
                continue;
            }

            try
            {
                file.Delete();
            }
            catch (IOException exception)
            {
                // The file is in use. The next run tries again.
                _logger.LogDebug(exception, "Couldn't delete '{FileName}'.", file.Name);
            }
        }

        return Task.CompletedTask;
    }
}
```

## Example 2: Registering the Task

```csharp
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.BackgroundTasks;
using OrchardCore.Modules;

public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IBackgroundTask, ExportFilesCleanupTask>();
    }
}
```

## Example 3: Not a Background Task

Deleting the drafts that nobody changed for 30 days looks similar, but the servers share the database. As a background task, every server would load and delete the same drafts. Write it as a job with a schedule, which one server runs, and which keeps its runs and errors:

```csharp
services.AddJob<DraftCleanupJob>(DraftCleanupJob.Name, job => job.Schedule = "0 2 * * *");
```

See `orchardcore-jobs` for the job itself.
