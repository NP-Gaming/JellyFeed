namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// Minimal public UI configuration returned to the Jellyfin web client.
/// </summary>
/// <param name="EnableSidebarInjection">Whether sidebar injection is enabled.</param>
/// <param name="SidebarLabel">Label displayed in the Jellyfin navigation sidebar.</param>
/// <param name="ShowUserAttribution">Whether user attribution is enabled.</param>
public sealed record ClientConfigDto(
    bool EnableSidebarInjection,
    string SidebarLabel,
    bool ShowUserAttribution);
