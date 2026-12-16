using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Registers JellyFeed with the Plugin Pages plugin once Jellyfin finishes startup.
/// </summary>
public sealed class PluginPagesStartupTask : IScheduledTask
{
    private readonly ILogger<PluginPagesStartupTask> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PluginPagesStartupTask"/> class.
    /// </summary>
    /// <param name="logger">Logger instance.</param>
    public PluginPagesStartupTask(ILogger<PluginPagesStartupTask> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => "JellyFeed Plugin Pages Registration";

    /// <inheritdoc />
    public string Key => "Jellyfin.Plugin.JellyFeed.PluginPagesStartup";

    /// <inheritdoc />
    public string Description => "Registers the JellyFeed user page with the Plugin Pages plugin.";

    /// <inheritdoc />
    public string Category => "Startup Services";

    /// <inheritdoc />
    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        progress.Report(0);

        PluginPagesIntegration.RegisterOrUpdatePage(_logger);

        progress.Report(100);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        return
        [
            new TaskTriggerInfo
            {
                Type = TaskTriggerInfoType.StartupTrigger
            }
        ];
    }
}
