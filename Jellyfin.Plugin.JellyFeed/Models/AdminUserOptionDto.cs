namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// User option returned to the admin plugin settings page.
/// </summary>
/// <param name="Id">The user ID in standard GUID format.</param>
/// <param name="Name">The username.</param>
public sealed record AdminUserOptionDto(
    string Id,
    string Name);
