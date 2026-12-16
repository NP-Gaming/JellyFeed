namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// Minimal public UI configuration returned to the Jellyfin web client.
/// </summary>
/// <param name="EnablePluginPage">Whether the JellyFeed Plugin Page is enabled.</param>
/// <param name="SidebarLabel">Label displayed for the JellyFeed page.</param>
/// <param name="ShowUserAttribution">Whether user attribution is enabled.</param>
public sealed record ClientConfigDto(
    bool EnablePluginPage,
    string SidebarLabel,
    bool ShowUserAttribution);
