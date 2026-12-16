using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Registers JellyFeed's <c>index.html</c> transformation with the File Transformation plugin at server startup.
/// </summary>
public sealed class FileTransformationStartupTask : IScheduledTask
{
    /// <summary>
    /// Stable GUID identifying JellyFeed's File Transformation registration.
    /// </summary>
    public static readonly Guid TransformationId = Guid.Parse("7b9c35f1-2a6e-4f10-8d95-4c8d1f7e2b31");

    private readonly ILogger<FileTransformationStartupTask> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="FileTransformationStartupTask"/> class.
    /// </summary>
    /// <param name="logger">Logger instance.</param>
    public FileTransformationStartupTask(ILogger<FileTransformationStartupTask> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    /// <summary>
    /// Gets a value indicating whether File Transformation registration succeeded during startup.
    /// </summary>
    public static bool IsRegistered { get; private set; }

    /// <summary>
    /// Gets a human-readable status describing the File Transformation registration state.
    /// </summary>
    public static string RegistrationStatus { get; private set; } = "Not yet initialized.";

    /// <inheritdoc />
    public string Name => "JellyFeed File Transformation Registration";

    /// <inheritdoc />
    public string Key => "Jellyfin.Plugin.JellyFeed.FileTransformationStartup";

    /// <inheritdoc />
    public string Description => "Registers JellyFeed's non-destructive index.html injection with the File Transformation plugin.";

    /// <inheritdoc />
    public string Category => "Startup Services";

    /// <inheritdoc />
    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        progress.Report(0);

        RegisterWithFileTransformation();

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

    private void RegisterWithFileTransformation()
    {
        try
        {
            var fileTransformationAssembly = AssemblyLoadContext.All
                .SelectMany(context => context.Assemblies)
                .FirstOrDefault(assembly =>
                    assembly.FullName?.Contains(".FileTransformation", StringComparison.OrdinalIgnoreCase) == true);

            if (fileTransformationAssembly is null)
            {
                IsRegistered = false;
                RegistrationStatus = "File Transformation plugin was not detected. Install File Transformation (v3+) to inject the JellyFeed sidebar link.";
                _logger.LogWarning("JellyFeed: {Status}", RegistrationStatus);
                return;
            }

            var pluginInterfaceType = fileTransformationAssembly.GetType("Jellyfin.Plugin.FileTransformation.PluginInterface");
            var registerMethod = pluginInterfaceType?.GetMethod("RegisterTransformation", BindingFlags.Public | BindingFlags.Static);
            var parameters = registerMethod?.GetParameters();

            if (registerMethod is null || parameters is null || parameters.Length != 1)
            {
                IsRegistered = false;
                RegistrationStatus = "File Transformation plugin was found, but its RegisterTransformation API signature did not match.";
                _logger.LogWarning("JellyFeed: {Status}", RegistrationStatus);
                return;
            }

            var payloadJson = JsonSerializer.Serialize(new
            {
                id = TransformationId,
                fileNamePattern = "index\\.html$",
                callbackAssembly = typeof(IndexHtmlTransformation).Assembly.FullName,
                callbackClass = typeof(IndexHtmlTransformation).FullName,
                callbackMethod = nameof(IndexHtmlTransformation.TransformIndexHtml)
            });

            // Construct the payload using File Transformation's own JObject type to avoid AssemblyLoadContext mismatches.
            var jObjectType = parameters[0].ParameterType;
            var parseMethod = jObjectType.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, [typeof(string)]);
            if (parseMethod is null)
            {
                IsRegistered = false;
                RegistrationStatus = "Unable to locate JObject.Parse on File Transformation's payload parameter type.";
                _logger.LogWarning("JellyFeed: {Status}", RegistrationStatus);
                return;
            }

            var payloadObject = parseMethod.Invoke(null, [payloadJson]);
            registerMethod.Invoke(null, [payloadObject]);

            IsRegistered = true;
            RegistrationStatus = "Connected to File Transformation (index.html injection active).";
            _logger.LogInformation("JellyFeed: Registered index.html transformation with File Transformation.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            IsRegistered = false;
            RegistrationStatus = $"Failed to register with File Transformation: {ex.Message}";
            _logger.LogError(ex, "JellyFeed: Error while registering index.html transformation.");
        }
    }
}
