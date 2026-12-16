using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Jellyfin.Plugin.JellyFeed.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Integrates JellyFeed with <c>IAmParadox27/jellyfin-plugin-pages</c> (v3+) via reflection.
/// </summary>
public static class PluginPagesIntegration
{
    /// <summary>
    /// Stable page identifier registered with Plugin Pages.
    /// </summary>
    public const string PageId = "Jellyfin.Plugin.JellyFeed";

    /// <summary>
    /// Controller route served by JellyFeed and fetched by Plugin Pages.
    /// </summary>
    public const string PageUrl = "/JellyFeed/Page";

    /// <summary>
    /// Material icon name shown next to the JellyFeed entry in the navigation menu.
    /// </summary>
    public const string PageIcon = "dynamic_feed";

    /// <summary>
    /// Gets a value indicating whether Plugin Pages registration succeeded.
    /// </summary>
    public static bool IsRegistered { get; private set; }

    /// <summary>
    /// Gets a human-readable status message describing the Plugin Pages integration state.
    /// </summary>
    public static string RegistrationStatus { get; private set; } = "Not yet initialized.";

    /// <summary>
    /// Callback invoked by Plugin Pages via reflection to decide whether the JellyFeed menu item should appear.
    /// </summary>
    /// <param name="pageId">The page ID being checked by Plugin Pages.</param>
    /// <returns><see langword="true"/> when the JellyFeed page is enabled in plugin settings.</returns>
    public static bool IsPageEnabled(string? pageId)
    {
        if (!string.IsNullOrEmpty(pageId)
            && !string.Equals(pageId, PageId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return Plugin.Instance?.Configuration.EnablePluginPage ?? true;
    }

    /// <summary>
    /// Builds the JSON payload expected by <c>Jellyfin.Plugin.PluginPages.PluginInterface.RegisterPage</c>.
    /// </summary>
    /// <param name="config">Current JellyFeed plugin configuration.</param>
    /// <returns>Serialized JSON payload string.</returns>
    public static string BuildRegistrationPayloadJson(PluginConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var displayText = string.IsNullOrWhiteSpace(config.SidebarLabel)
            ? "JellyFeed"
            : config.SidebarLabel.Trim();

        return JsonSerializer.Serialize(new
        {
            Id = PageId,
            Url = PageUrl,
            DisplayText = displayText,
            Icon = PageIcon,
            IsEnabledAssembly = typeof(PluginPagesIntegration).Assembly.GetName().Name,
            IsEnabledClass = nameof(PluginPagesIntegration),
            IsEnabledMethod = nameof(IsPageEnabled)
        });
    }

    /// <summary>
    /// Registers or refreshes JellyFeed's page with the installed Plugin Pages plugin.
    /// Fails open cleanly if Plugin Pages is not installed.
    /// </summary>
    /// <param name="logger">Optional logger for diagnostics.</param>
    public static void RegisterOrUpdatePage(ILogger? logger)
    {
        try
        {
            var pluginPagesAssembly = AssemblyLoadContext.All
                .SelectMany(context => context.Assemblies)
                .FirstOrDefault(assembly =>
                    assembly.FullName?.Contains("Jellyfin.Plugin.PluginPages", StringComparison.OrdinalIgnoreCase) == true);

            if (pluginPagesAssembly is null)
            {
                IsRegistered = false;
                RegistrationStatus = "Plugin Pages plugin was not detected. Install Plugin Pages (v3+, which uses File Transformation) so JellyFeed appears in the Jellyfin menu.";
                logger?.LogWarning("JellyFeed: {Status}", RegistrationStatus);
                return;
            }

            var pluginInterfaceType = pluginPagesAssembly.GetType("Jellyfin.Plugin.PluginPages.PluginInterface");
            var registerMethod = pluginInterfaceType?.GetMethod("RegisterPage", BindingFlags.Public | BindingFlags.Static);
            var removeMethod = pluginInterfaceType?.GetMethod("RemovePage", BindingFlags.Public | BindingFlags.Static);
            var parameters = registerMethod?.GetParameters();

            if (registerMethod is null || parameters is null || parameters.Length != 1)
            {
                IsRegistered = false;
                RegistrationStatus = "Plugin Pages was detected, but its v3 RegisterPage API was not found. Please update Plugin Pages to v3+ for Jellyfin 12.";
                logger?.LogWarning("JellyFeed: {Status}", RegistrationStatus);
                return;
            }

            // Remove any prior registration first so updated DisplayText takes effect without restarting Jellyfin.
            removeMethod?.Invoke(null, [PageId]);

            var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
            var payloadJson = BuildRegistrationPayloadJson(config);

            // Construct the JObject using Plugin Pages' own loaded type to avoid AssemblyLoadContext mismatches.
            var jObjectType = parameters[0].ParameterType;
            var parseMethod = jObjectType.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, [typeof(string)]);
            if (parseMethod is null)
            {
                IsRegistered = false;
                RegistrationStatus = "Unable to locate JObject.Parse on Plugin Pages' RegisterPage parameter type.";
                logger?.LogWarning("JellyFeed: {Status}", RegistrationStatus);
                return;
            }

            var payloadObject = parseMethod.Invoke(null, [payloadJson]);
            registerMethod.Invoke(null, [payloadObject]);

            IsRegistered = true;
            RegistrationStatus = config.EnablePluginPage
                ? "Connected to Plugin Pages (JellyFeed page registered)."
                : "Connected to Plugin Pages (JellyFeed page is currently hidden via settings).";
            logger?.LogInformation("JellyFeed: Registered page '{PageId}' with Plugin Pages.", PageId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            IsRegistered = false;
            RegistrationStatus = $"Failed to register with Plugin Pages: {ex.Message}";
            logger?.LogError(ex, "JellyFeed: Error while registering page with Plugin Pages.");
        }
    }
}
